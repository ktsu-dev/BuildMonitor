// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor;

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Hexa.NET.ImGui;
using ktsu.Extensions;
using ktsu.ImGui.App;
using ktsu.ImGui.Popups;
using ktsu.ImGui.Probes;
using ktsu.ImGui.Styler;
using ktsu.ImGui.Widgets;
using ktsu.TextFilter;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Main application class orchestrates many components")]
internal static class BuildMonitor
{
	internal static AppData AppData { get; set; } = new();
	private static bool ShouldSaveAppData { get; set; }

	private static Stopwatch ProviderRefreshTimer { get; } = new Stopwatch();

	private static int ProviderRefreshTimeout { get; set; } = 300;

	internal static object SyncLock { get; } = new();

	internal static ConcurrentDictionary<BuildId, BuildSync> BuildSyncCollection { get; } = [];
	internal static ConcurrentDictionary<RunId, RunSync> RunSyncCollection { get; } = [];

	private static Task UpdateTask { get; set; } = Task.CompletedTask;

	/// <summary>
	/// Gets or sets the in-flight requests, each key with the number of requests running under it.
	/// Two ongoing runs of one GitHub workflow poll under the same key, so a key stays while any of
	/// its requests is still running.
	/// </summary>
	internal static ConcurrentDictionary<string, int> ActiveRequests { get; set; } = [];

	/// <summary>
	/// Gets or sets a value indicating whether the providers are polled. Always true in the
	/// application; the UI tests turn it off so the seeded builds are drawn as they were seeded,
	/// with no request reaching GitHub or Azure DevOps.
	/// </summary>
	internal static bool PollProviders { get; set; } = true;

	private static void Main()
	{
		AppData = AppData.LoadOrCreate();
		ImGuiApp.Start(BuildConfig());
	}

	/// <summary>
	/// Builds the configuration <see cref="Main"/> starts the application with, so the UI tests drive
	/// the same setup rather than a copy of it.
	/// </summary>
	internal static ImGuiAppConfig BuildConfig() => new()
	{
		Title = Strings.ApplicationName,
		InitialWindowState = AppData.WindowState,
		OnStart = OnStart,
		OnRender = OnRender,
		OnAppMenu = OnAppMenu,
		OnMoveOrResize = OnMoveOrResize
	};

	/// <summary>
	/// Puts the static state back as a fresh process has it, for UI tests that start the application
	/// more than once in one process.
	/// </summary>
	internal static void ResetState()
	{
		AppData = new();
		ShouldSaveAppData = false;
		PollProviders = true;
		UpdateTask = Task.CompletedTask;
		ProviderRefreshTimer.Reset();
		BuildSyncCollection.Clear();
		RunSyncCollection.Clear();
		ActiveRequests.Clear();
		CurrentErrorDetails = string.Empty;

		foreach (string tabId in CurrentOwnerTabIds)
		{
			_ = OwnerTabPanel.RemoveTab(tabId);
		}

		CurrentOwnerTabIds.Clear();
		Log.Clear();
	}

	private static void OnMoveOrResize()
	{
		AppData.WindowState = ImGuiApp.WindowState;
		QueueSaveAppData();
	}

	private static void OnStart()
	{
		Log.Info("Build Monitor starting...");

		bool needsSave = false;

		needsSave |= AppData.BuildProviders.TryAdd(GitHub.BuildProviderName, new GitHub());
		needsSave |= AppData.BuildProviders.TryAdd(AzureDevOps.BuildProviderName, new AzureDevOps());

		// add more providers here as needed

		int migratedTokens = TokenStorage.MigrateLegacyTokens(AppData.BuildProviders.Values);
		if (migratedTokens > 0)
		{
			Log.Info($"Moved {migratedTokens} access token(s) out of the app data file into the OS secret store");
			needsSave = true;
		}

		if (needsSave)
		{
			QueueSaveAppData();
		}

		Log.Info($"Initialized {AppData.BuildProviders.Count} build providers");
		if (PollProviders)
		{
			UpdateTask = UpdateAsync();
		}
	}

	private static readonly Dictionary<string, float> DefaultColumnWidths = new()
	{
		["##buildStatus"] = 60f,
		[Strings.Owner] = 150f,
		[Strings.Repository] = 150f,
		[Strings.BuildName] = 200f,
		[Strings.Branch] = 150f,
		[Strings.Status] = 80f,
		[Strings.LastRun] = 180f,
		[Strings.Duration] = 80f,
		[Strings.Estimate] = 80f,
		[Strings.History] = 80f,
		[Strings.Progress] = 100f,
		[Strings.ETA] = 80f,
		[Strings.Errors] = 200f,
		[Strings.NextUpdate] = 100f,
	};

	private static ImGuiPopups.Prompt ErrorDetailsPopup { get; } = new();
	private static string CurrentErrorDetails { get; set; } = string.Empty;

	private static ImGuiWidgets.TabPanel OwnerTabPanel { get; } = new("OwnerTabPanel", false, true, OnOwnerTabChanged);
	private static HashSet<string> CurrentOwnerTabIds { get; } = [];
	private const string AllOwnersTabId = "__all__";
	private const string LogsTabId = "__logs__";

	private static void OnOwnerTabChanged(string tabId)
	{
		AppData.SelectedOwnerTabId = tabId;
		QueueSaveAppData();
	}

	private static float GetColumnWidth(string columnName)
	{
		if (AppData.ColumnWidths.TryGetValue(columnName, out float width) &&
			width >= 1f && width <= 10000f && float.IsFinite(width))
		{
			return width;
		}

		return DefaultColumnWidths.GetValueOrDefault(columnName, 80f);
	}

	// Workaround for a binding bug in Hexa.NET.ImGui's ImGuiTableColumn struct layout.
	//
	// The binding declares ImGuiTableColumnIdx and ImGuiTableDrawChannelIdx fields as sbyte/byte
	// where native Dear ImGui uses ImS16/ImU16. Eight fields are affected; each should occupy
	// 2 bytes and occupies 1, leaving the C# struct 8 bytes smaller than the native one.
	//
	// Measured against Hexa.NET.ImGui 2.2.9: sizeof(ImGuiTableColumn) is 108, and all eight
	// affected fields sit contiguously at offsets 86-93 at one byte apiece. The native stride is
	// therefore 116, so reading a column needs manual pointer arithmetic rather than
	// sizeof(ImGuiTableColumn).
	//
	// Tracked in ktsu-dev/BuildMonitor#258, which also covers reporting the bug upstream; no
	// upstream issue has been filed yet.
	private const int ImGuiTableColumnSizeDifference = 8;

	// WidthGiven sits immediately after Flags, which is 4 bytes.
	private const int WidthGivenOffset = 4;

	/// <summary>
	/// The fields Hexa.NET.ImGui binds one byte too narrow. Native Dear ImGui gives each of these
	/// two bytes: the first five are ImGuiTableColumnIdx (ImS16), the last three are
	/// ImGuiTableDrawChannelIdx (ImU16).
	/// </summary>
	private static readonly string[] NarrowlyBoundColumnFields =
	[
		nameof(ImGuiTableColumn.DisplayOrder),
		nameof(ImGuiTableColumn.IndexWithinEnabledSet),
		nameof(ImGuiTableColumn.PrevEnabledColumn),
		nameof(ImGuiTableColumn.NextEnabledColumn),
		nameof(ImGuiTableColumn.SortOrder),
		nameof(ImGuiTableColumn.DrawChannelCurrent),
		nameof(ImGuiTableColumn.DrawChannelFrozen),
		nameof(ImGuiTableColumn.DrawChannelUnfrozen),
	];

	/// <summary>
	/// The native stride of ImGuiTableColumn, or <see langword="null"/> when the binding's layout
	/// is not one this workaround understands and reading it would be unsafe.
	/// </summary>
	/// <remarks>
	/// This was previously two <see cref="Debug.Assert(bool, string)"/> calls, which are compiled
	/// out of a Release build. If the binding were fixed, or Dear ImGui reordered the struct, a
	/// Release build would have gone on applying an offset that no longer matched and read from
	/// the wrong address -- silently, with nothing to notice it. Probing once at first use and
	/// degrading to null instead means the widths simply stop being tracked, which
	/// <see cref="GetColumnWidth"/> already handles by falling back to the saved or default value.
	/// </remarks>
	private static readonly int? NativeImGuiTableColumnSize = ProbeNativeImGuiTableColumnSize();

	/// <summary>
	/// Determines the native stride of ImGuiTableColumn by measuring the binding directly.
	/// </summary>
	/// <returns>The stride, or <see langword="null"/> if the layout is not recognised.</returns>
	/// <remarks>
	/// Measuring the affected fields is deliberate rather than comparing sizeof against a constant.
	/// A size threshold only ever infers the bug: it cannot tell a fixed binding from one whose
	/// struct grew for an unrelated reason, and the "native is about 112 bytes" figure this code
	/// used to carry does not even agree with the measured 108 + 8. Counting the bytes those eight
	/// fields actually occupy tests the bug itself, so a fixed binding is recognised as fixed and
	/// anything else is refused rather than guessed at.
	/// </remarks>
	private static unsafe int? ProbeNativeImGuiTableColumnSize()
	{
		int csharpSize = sizeof(ImGuiTableColumn);
		int widthGivenOffset;
		int narrowFieldBytes = 0;

		try
		{
			widthGivenOffset = Marshal.OffsetOf<ImGuiTableColumn>(nameof(ImGuiTableColumn.WidthGiven)).ToInt32();

			foreach (string fieldName in NarrowlyBoundColumnFields)
			{
				FieldInfo? field = typeof(ImGuiTableColumn).GetField(fieldName);
				if (field is null)
				{
					Log.Warning(
						$"ImGuiTableColumn has no field named {fieldName}, so the struct layout is not one " +
						"this workaround understands. Column width persistence is disabled. See BuildMonitor#258.");
					return null;
				}

				narrowFieldBytes += Marshal.SizeOf(field.FieldType);
			}
		}
		catch (ArgumentException ex)
		{
			// Marshal rejects a type it cannot marshal. These calls previously sat inside a
			// Debug.Assert and so never ran in a Release build; running them unconditionally must
			// not be able to take the application down, and this runs from a static initializer
			// where an escaping exception becomes a TypeInitializationException.
			Log.Warning(
				$"Could not read the ImGuiTableColumn layout ({ex.Message}), so column width " +
				"persistence is disabled. See BuildMonitor#258.");
			return null;
		}

		int? stride = ResolveNativeColumnStride(csharpSize, widthGivenOffset, narrowFieldBytes);

		if (stride is null)
		{
			Log.Warning(
				$"The ImGuiTableColumn layout was not recognised (size {csharpSize}, WidthGiven at " +
				$"{widthGivenOffset}, index fields occupying {narrowFieldBytes} bytes). Column width " +
				"persistence is disabled rather than guessing at the stride. See BuildMonitor#258.");
		}
		else if (stride == csharpSize)
		{
			Log.Info(
				"Hexa.NET.ImGui now binds the ImGuiTableColumn index fields at their native width. " +
				"The struct size workaround is no longer needed and can be removed. See BuildMonitor#258.");
		}

		return stride;
	}

	/// <summary>
	/// Decides the native stride of ImGuiTableColumn from a measured layout.
	/// </summary>
	/// <param name="csharpSize">The value of <c>sizeof(ImGuiTableColumn)</c>.</param>
	/// <param name="widthGivenOffset">The measured byte offset of the WidthGiven field.</param>
	/// <param name="narrowFieldBytes">
	/// The total bytes the fields in <see cref="NarrowlyBoundColumnFields"/> occupy.
	/// </param>
	/// <returns>
	/// The native stride, or <see langword="null"/> when the layout is not one this workaround
	/// understands and reading it would be unsafe.
	/// </returns>
	/// <remarks>
	/// This is deliberately separate from <see cref="ProbeNativeImGuiTableColumnSize"/> and takes
	/// its measurements as plain integers. The probe needs <c>unsafe</c>, reflection and a real
	/// Hexa.NET.ImGui type, none of which a test can vary; the decision it makes is the part worth
	/// testing, and expressed this way every branch -- including the ones that cannot be reached
	/// with the binding currently referenced -- is reachable from a unit test.
	///
	/// Measuring the affected fields is also deliberate rather than comparing
	/// <paramref name="csharpSize"/> against a constant. A size threshold only ever infers the bug:
	/// it cannot tell a fixed binding from one whose struct grew for an unrelated reason, and the
	/// "native is about 112 bytes" figure this code used to carry does not even agree with the
	/// measured 108 + 8. Counting the bytes those eight fields actually occupy tests the bug
	/// itself, so a fixed binding is recognised as fixed and anything else is refused.
	/// </remarks>
	internal static int? ResolveNativeColumnStride(int csharpSize, int widthGivenOffset, int narrowFieldBytes)
	{
		if (widthGivenOffset != WidthGivenOffset)
		{
			return null;
		}

		// One byte each: the binding is still narrow, so native is this many bytes wider.
		if (narrowFieldBytes == NarrowlyBoundColumnFields.Length)
		{
			return csharpSize + ImGuiTableColumnSizeDifference;
		}

		// Two bytes each: the binding has been fixed and now matches native, so sizeof is correct
		// and the workaround should be removed along with this whole probe.
		return narrowFieldBytes == NarrowlyBoundColumnFields.Length * 2 ? csharpSize : null;
	}

	private static unsafe void SaveColumnWidth(string columnName, int columnIndex)
	{
		// Null means the layout probe rejected the binding, so there is no address we can trust.
		if (NativeImGuiTableColumnSize is not int nativeStructSize)
		{
			return;
		}

		ImGuiTablePtr table = ImGuiP.GetCurrentTable();
		if (table.Handle == null || columnIndex < 0 || columnIndex >= table.Handle->ColumnsCount)
		{
			return;
		}

		// Manual pointer arithmetic against the probed native stride, which is wider than
		// sizeof(ImGuiTableColumn) -- see ProbeNativeImGuiTableColumnSize above.
		byte* basePtr = (byte*)table.Handle->Columns.Data;
		byte* columnAddress = basePtr + (columnIndex * nativeStructSize);

		float currentWidth = *(float*)(columnAddress + WidthGivenOffset);

		if (currentWidth < 1f || currentWidth > 10000f || !float.IsFinite(currentWidth))
		{
			return;
		}

		if (!AppData.ColumnWidths.TryGetValue(columnName, out float savedWidth) ||
			Math.Abs(savedWidth - currentWidth) > 1f)
		{
			AppData.ColumnWidths[columnName] = currentWidth;
			QueueSaveAppData();
		}
	}

	private static void RenderFilterSearchBox(
		string id,
		ref string filterText,
		ref TextFilterType filterType,
		ref TextFilterMatchOptions filterMatchOptions)
	{
		if (ImGui.TableNextColumn())
		{
			ImGui.SetNextItemWidth(-1);
			string text = filterText;
			SearchBoxOptions options = new(Label: id, FilterType: filterType, MatchOptions: filterMatchOptions);
			ImGuiWidgets.SearchBox(ref options, ref text);
			if (text != filterText || options.FilterType != filterType || options.MatchOptions != filterMatchOptions)
			{
				filterText = text;
				filterType = options.FilterType;
				filterMatchOptions = options.MatchOptions;
				QueueSaveAppData();
			}
		}
	}

	private static void RenderFilterRow()
	{
		ImGui.TableNextRow();
		ImGui.TableNextColumn(); // Skip status column

		string filterOwner = AppData.FilterOwner;
		TextFilterType filterOwnerType = AppData.FilterOwnerType;
		TextFilterMatchOptions filterOwnerMatchOptions = AppData.FilterOwnerMatchOptions;
		RenderFilterSearchBox("##FilterOwner", ref filterOwner, ref filterOwnerType, ref filterOwnerMatchOptions);
		AppData.FilterOwner = filterOwner;
		AppData.FilterOwnerType = filterOwnerType;
		AppData.FilterOwnerMatchOptions = filterOwnerMatchOptions;

		string filterRepository = AppData.FilterRepository;
		TextFilterType filterRepositoryType = AppData.FilterRepositoryType;
		TextFilterMatchOptions filterRepositoryMatchOptions = AppData.FilterRepositoryMatchOptions;
		RenderFilterSearchBox("##FilterRepository", ref filterRepository, ref filterRepositoryType, ref filterRepositoryMatchOptions);
		AppData.FilterRepository = filterRepository;
		AppData.FilterRepositoryType = filterRepositoryType;
		AppData.FilterRepositoryMatchOptions = filterRepositoryMatchOptions;

		string filterBuildName = AppData.FilterBuildName;
		TextFilterType filterBuildNameType = AppData.FilterBuildNameType;
		TextFilterMatchOptions filterBuildNameMatchOptions = AppData.FilterBuildNameMatchOptions;
		RenderFilterSearchBox("##FilterBuildName", ref filterBuildName, ref filterBuildNameType, ref filterBuildNameMatchOptions);
		AppData.FilterBuildName = filterBuildName;
		AppData.FilterBuildNameType = filterBuildNameType;
		AppData.FilterBuildNameMatchOptions = filterBuildNameMatchOptions;

		string filterBranch = AppData.FilterBranch;
		TextFilterType filterBranchType = AppData.FilterBranchType;
		TextFilterMatchOptions filterBranchMatchOptions = AppData.FilterBranchMatchOptions;
		RenderFilterSearchBox("##FilterBranch", ref filterBranch, ref filterBranchType, ref filterBranchMatchOptions);
		AppData.FilterBranch = filterBranch;
		AppData.FilterBranchType = filterBranchType;
		AppData.FilterBranchMatchOptions = filterBranchMatchOptions;

		string filterStatus = AppData.FilterStatus;
		TextFilterType filterStatusType = AppData.FilterStatusType;
		TextFilterMatchOptions filterStatusMatchOptions = AppData.FilterStatusMatchOptions;
		RenderFilterSearchBox("##FilterStatus", ref filterStatus, ref filterStatusType, ref filterStatusMatchOptions);
		AppData.FilterStatus = filterStatus;
		AppData.FilterStatusType = filterStatusType;
		AppData.FilterStatusMatchOptions = filterStatusMatchOptions;
	}

	private static void OnRender(float dt)
	{
		if (PollProviders && UpdateTask.IsCompleted)
		{
			if (UpdateTask.IsFaulted && UpdateTask.Exception is not null)
			{
				Log.Error($"Update loop failed: {UpdateTask.Exception.InnerException?.Message ?? UpdateTask.Exception.Message}");
			}

			UpdateTask = UpdateAsync();
		}

		foreach ((BuildProviderName? _, BuildProvider? buildProvider) in AppData.BuildProviders)
		{
			buildProvider.Tick();
		}

		RenderProviderStatusBar();
		UpdateOwnerTabs();
		OwnerTabPanel.Draw();

		ShowPopupsIfRequired();
		SaveSettingsIfRequired();
	}

	private static void UpdateOwnerTabs()
	{
		// Build expected tabs based on provider type:
		// - GitHub: one tab per owner (org/user)
		// - Azure DevOps: one tab per account (the provider itself)
		// - Always include Logs tab
		HashSet<string> expectedTabIds = [AllOwnersTabId, LogsTabId];
		Dictionary<string, (string Label, Action Content)> tabsToCreate = [];

		foreach ((BuildProviderName providerName, BuildProvider provider) in AppData.BuildProviders)
		{
			if (provider is GitHub)
			{
				// GitHub: create tabs per owner
				foreach ((OwnerName ownerName, Owner owner) in provider.Owners)
				{
					string tabId = $"GitHub:{ownerName}";
					expectedTabIds.Add(tabId);
					if (!CurrentOwnerTabIds.Contains(tabId))
					{
						Owner capturedOwner = owner;
						tabsToCreate[tabId] = (ownerName.ToString(), () => RenderOwnerTab(capturedOwner));
					}
				}
			}
			else if (provider is AzureDevOps adoProvider)
			{
				// Azure DevOps: create one tab per account
				string accountId = adoProvider.AccountId;
				if (!string.IsNullOrEmpty(accountId) && !adoProvider.Owners.IsEmpty)
				{
					string tabId = $"ADO:{accountId}";
					expectedTabIds.Add(tabId);
					if (!CurrentOwnerTabIds.Contains(tabId))
					{
						BuildProvider capturedProvider = provider;
						tabsToCreate[tabId] = (accountId, () => RenderProviderTab(capturedProvider));
					}
				}
			}
		}

		// Add "All" tab if not present
		if (!CurrentOwnerTabIds.Contains(AllOwnersTabId))
		{
			_ = OwnerTabPanel.AddTab(AllOwnersTabId, Strings.All, RenderAllOwnersTab);
			_ = CurrentOwnerTabIds.Add(AllOwnersTabId);
		}

		// Add new tabs (sorted by label for consistent ordering)
		foreach ((string tabId, (string label, Action content)) in tabsToCreate.OrderBy(t => t.Value.Label))
		{
			_ = OwnerTabPanel.AddTab(tabId, label, content);
			_ = CurrentOwnerTabIds.Add(tabId);
		}

		// Add "Logs" tab if not present (add at the end)
		if (!CurrentOwnerTabIds.Contains(LogsTabId))
		{
			_ = OwnerTabPanel.AddTab(LogsTabId, Strings.Logs, RenderLogsTab);
			_ = CurrentOwnerTabIds.Add(LogsTabId);
		}

		// Remove tabs that no longer exist
		List<string> tabsToRemove = [.. CurrentOwnerTabIds.Where(id => !expectedTabIds.Contains(id))];
		foreach (string tabId in tabsToRemove)
		{
			_ = OwnerTabPanel.RemoveTab(tabId);
			_ = CurrentOwnerTabIds.Remove(tabId);
		}

		// Restore selected tab if set
		if (AppData.SelectedOwnerTabId != null &&
			CurrentOwnerTabIds.Contains(AppData.SelectedOwnerTabId) &&
			OwnerTabPanel.ActiveTabId != AppData.SelectedOwnerTabId)
		{
			int tabIndex = OwnerTabPanel.GetTabIndex(AppData.SelectedOwnerTabId);
			if (tabIndex >= 0)
			{
				OwnerTabPanel.ActiveTabIndex = tabIndex;
			}
		}
	}

	private static void RenderAllOwnersTab() => RenderBuildTable(null, null);

	private static void RenderOwnerTab(Owner owner) => RenderBuildTable(owner, null);

	private static void RenderProviderTab(BuildProvider provider) => RenderBuildTable(null, provider);

	private static void RenderLogsTab()
	{
		if (ImGui.Button(Strings.ClearLogs))
		{
			Log.Clear();
		}

		ImGui.Separator();

		// Create a scrollable region for logs
		if (ImGui.BeginChild("LogsScrollRegion", new System.Numerics.Vector2(0, 0), ImGuiChildFlags.None, ImGuiWindowFlags.HorizontalScrollbar))
		{
			foreach (LogEntry entry in Log.GetEntries())
			{
				ImColor color = entry.Level switch
				{
					LogLevel.Debug => Palette.Neutral.Gray,
					LogLevel.Info => Palette.Neutral.White,
					LogLevel.Warning => Palette.Basic.Yellow,
					LogLevel.Error => Palette.Basic.Red,
					_ => Palette.Neutral.White,
				};

				using (new ScopedTextColor(color))
				{
					string timestamp = entry.Timestamp.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
					string levelStr = entry.Level.ToString().ToUpperInvariant();
					ImGui.TextUnformatted($"[{timestamp}] [{levelStr}] {entry.Message}");
				}
			}

			// Auto-scroll to bottom if we're already at the bottom
			if (ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 20)
			{
				ImGui.SetScrollHereY(1.0f);
			}
		}
		ImGui.EndChild();
	}

	private static void RenderBuildTable(Owner? filterOwner, BuildProvider? filterProvider)
	{
		if (ImGui.BeginTable(Strings.Builds, DefaultColumnWidths.Count, ImGuiTableFlags.Resizable | ImGuiTableFlags.RowBg))
		{
			foreach (string columnName in DefaultColumnWidths.Keys)
			{
				ImGui.TableSetupColumn(columnName, ImGuiTableColumnFlags.WidthFixed, GetColumnWidth(columnName));
			}

			ImGui.TableHeadersRow();

			RenderFilterRow();

			// Group runs by (Build, Branch) and iterate
			IEnumerable<(BuildProviderName Name, BuildProvider Provider)> providers = filterProvider != null
				? [(filterProvider.Name, filterProvider)]
				: AppData.BuildProviders.Select(p => (p.Key, p.Value));

			IEnumerable<(Owner Owner, BuildProvider Provider)> owners = filterOwner != null
				? [(filterOwner, filterOwner.BuildProvider)]
				: providers.SelectMany(p => p.Provider.Owners.Select(o => (o.Value, p.Provider)));

			// Collect all repositories for tracking which ones have builds/runs
			List<Repository> allRepositories = [.. owners
				.SelectMany(o => o.Owner.Repositories.Values)];

			HashSet<RepositoryId> repositoriesWithRows = [];

			IOrderedEnumerable<(Build Build, BranchName Branch, List<Run> Runs)> buildBranches = owners
				.SelectMany(o => o.Owner.Repositories)
				.SelectMany(r => r.Value.Builds)
				.SelectMany(b => b.Value.Runs.Values
					.GroupBy(r => r.Branch)
					.Select(g => (Build: b.Value, Branch: g.Key, Runs: g.OrderByDescending(r => r.Started).ToList())))
				.OrderByDescending(x => x.Runs.FirstOrDefault()?.Started ?? DateTimeOffset.MinValue);

			foreach ((Build build, BranchName branch, List<Run> branchRuns) in buildBranches)
			{
				RenderBuildBranchRow(build, branch, branchRuns);
				_ = repositoriesWithRows.Add(build.Repository.Id);
			}

			// Show repositories that have no workflows/builds
			foreach (Repository repository in allRepositories.Where(r => !repositoriesWithRows.Contains(r.Id)))
			{
				RenderEmptyRepositoryRow(repository);
			}

			int saveColIndex = 0;
			foreach (string columnName in DefaultColumnWidths.Keys)
			{
				SaveColumnWidth(columnName, saveColIndex);
				saveColIndex++;
			}

			ImGui.EndTable();
		}
	}

	private static string MakeDurationFormat(TimeSpan duration)
	{
		string format = @"hh\:mm\:ss";
		if (duration.Days > 0)
		{
			format = @"d\.hh\:mm\:ss";
		}

		return format;
	}

	private static string MakeBuildDisplayName(Build build)
	{
		string displayName = build.Name;
		if (displayName.EndsWithOrdinal(".yml"))
		{
			displayName = displayName.RemoveSuffix(".yml");
		}

		if (displayName.StartsWithOrdinal(".github/workflows/"))
		{
			displayName = displayName.RemovePrefix(".github/workflows/");
		}

		return displayName;
	}

	private static string MakeRepositoryDisplayName(Build build)
	{
		string repoName = build.Repository.Name;
		string ownerName = build.Owner.Name;

		// Remove owner name prefix if present (e.g., "ktsu-dev-" from "ktsu-dev-BuildMonitor")
		if (repoName.StartsWithOrdinal(ownerName + "-"))
		{
			repoName = repoName.RemovePrefix(ownerName + "-");
		}
		else if (repoName.StartsWithOrdinal(ownerName + "."))
		{
			repoName = repoName.RemovePrefix(ownerName + ".");
		}
		else if (repoName.StartsWithOrdinal(ownerName + "_"))
		{
			repoName = repoName.RemovePrefix(ownerName + "_");
		}

		return repoName;
	}

	internal static bool ShouldShowBuildBranch(Build build, BranchName branch)
	{
		bool shouldShow = true;
		if (!string.IsNullOrEmpty(AppData.FilterOwner))
		{
			shouldShow &= ColumnFilter.IsMatch(build.Owner.Name.ToString(), AppData.FilterOwner, AppData.FilterOwnerType, AppData.FilterOwnerMatchOptions);
		}

		if (!string.IsNullOrEmpty(AppData.FilterRepository))
		{
			string displayRepository = MakeRepositoryDisplayName(build);
			shouldShow &= ColumnFilter.IsMatch(displayRepository, AppData.FilterRepository, AppData.FilterRepositoryType, AppData.FilterRepositoryMatchOptions);
		}

		if (!string.IsNullOrEmpty(AppData.FilterBuildName))
		{
			string displayName = MakeBuildDisplayName(build);
			shouldShow &= ColumnFilter.IsMatch(displayName, AppData.FilterBuildName, AppData.FilterBuildNameType, AppData.FilterBuildNameMatchOptions);
		}

		if (!string.IsNullOrEmpty(AppData.FilterBranch))
		{
			shouldShow &= ColumnFilter.IsMatch(branch.ToString(), AppData.FilterBranch, AppData.FilterBranchType, AppData.FilterBranchMatchOptions);
		}

		if (!string.IsNullOrEmpty(AppData.FilterStatus))
		{
			Run? latestRun = build.Runs.Values
				.Where(r => r.Branch == branch)
				.OrderByDescending(r => r.Started)
				.FirstOrDefault();
			if (latestRun is not null)
			{
				shouldShow &= ColumnFilter.IsMatch(latestRun.Status.ToString(), AppData.FilterStatus, AppData.FilterStatusType, AppData.FilterStatusMatchOptions);
			}
		}

		return shouldShow;
	}

	/// <summary>
	/// Picks the runs the History column shows from a branch's runs, most recent first.
	/// </summary>
	/// <remarks>
	/// The indicators are drawn left to right, and a column too narrow for all of them clips on the
	/// right, so the newest come first: clipping then drops the oldest runs rather than the newest.
	/// </remarks>
	/// <param name="branchRuns">The branch's runs, most recent first.</param>
	/// <returns>Up to five runs that were not canceled, in the order they are drawn.</returns>
	internal static List<Run> SelectHistoryRuns(IEnumerable<Run> branchRuns)
	{
		const int recentRuns = 5;

		return [.. branchRuns
			.Where(r => r.Status != RunStatus.Canceled)
			.Take(recentRuns)];
	}

	private static void ShowBranchHistory(List<Run> branchRuns)
	{
		foreach (Run? run in SelectHistoryRuns(branchRuns))
		{
			ImGui.SameLine();
			ImGuiWidgets.ColorIndicator(GetStatusColor(run.Status), true);
		}
	}

	private static void RenderBuildBranchRow(Build build, BranchName branch, List<Run> branchRuns)
	{
		if (!ShouldShowBuildBranch(build, branch))
		{
			return;
		}

		Run? latestRun = branchRuns.FirstOrDefault();
		if (latestRun is null)
		{
			return;
		}

		bool shouldOpenContextMenu = RenderBuildBranchRowColumns(build, branch, branchRuns, latestRun);
		RenderBuildBranchContextMenu(build, branch, latestRun, shouldOpenContextMenu);
	}

	private static void RenderEmptyRepositoryRow(Repository repository)
	{
		if (!ShouldShowEmptyRepository(repository))
		{
			return;
		}

		ImGui.TableNextRow();

		// Status column - gray indicator for no builds
		if (ImGui.TableNextColumn())
		{
			ImGuiWidgets.ColorIndicator(Palette.Neutral.Gray, true);
		}

		// Owner column
		_ = RenderTextColumn(repository.Owner.Name);

		// Repository column
		_ = RenderRepositoryColumn(repository);

		// Build Name column - show "No workflows" in gray
		if (ImGui.TableNextColumn())
		{
			using (new ScopedTextColor(Palette.Neutral.Gray))
			{
				ImGui.TextUnformatted(Strings.NoWorkflows);
			}
		}

		// Remaining columns - empty
		for (int i = 0; i < 10; i++)
		{
			if (ImGui.TableNextColumn())
			{
				ImGui.Dummy(new(1, 1));
			}
		}
	}

	internal static bool ShouldShowEmptyRepository(Repository repository)
	{
		bool shouldShow = true;

		if (!string.IsNullOrEmpty(AppData.FilterOwner))
		{
			shouldShow &= ColumnFilter.IsMatch(repository.Owner.Name.ToString(), AppData.FilterOwner, AppData.FilterOwnerType, AppData.FilterOwnerMatchOptions);
		}

		if (!string.IsNullOrEmpty(AppData.FilterRepository))
		{
			string displayRepository = MakeRepositoryDisplayName(repository);
			shouldShow &= ColumnFilter.IsMatch(displayRepository, AppData.FilterRepository, AppData.FilterRepositoryType, AppData.FilterRepositoryMatchOptions);
		}

		// If there's a build name, branch, or status filter, hide empty repositories
		// (they can't match these filters since they have no builds/runs)
		if (!string.IsNullOrEmpty(AppData.FilterBuildName) ||
			!string.IsNullOrEmpty(AppData.FilterBranch) ||
			!string.IsNullOrEmpty(AppData.FilterStatus))
		{
			return false;
		}

		return shouldShow;
	}

	private static string MakeRepositoryDisplayName(Repository repository)
	{
		string repoName = repository.Name;
		string ownerName = repository.Owner.Name;

		// Remove owner name prefix if present (e.g., "ktsu-dev-" from "ktsu-dev-BuildMonitor")
		if (repoName.StartsWithOrdinal(ownerName + "-"))
		{
			repoName = repoName.RemovePrefix(ownerName + "-");
		}
		else if (repoName.StartsWithOrdinal(ownerName + "."))
		{
			repoName = repoName.RemovePrefix(ownerName + ".");
		}
		else if (repoName.StartsWithOrdinal(ownerName + "_"))
		{
			repoName = repoName.RemovePrefix(ownerName + "_");
		}

		return repoName;
	}

	private static bool RenderBuildBranchRowColumns(Build build, BranchName branch, List<Run> branchRuns, Run latestRun)
	{
		bool isOngoing = latestRun.IsOngoing;
		// Use branch-specific estimation for more accurate estimates
		TimeSpan estimate = build.CalculateEstimatedDuration(branch);
		(TimeSpan duration, TimeSpan eta, double progress) = MeasureRun(latestRun, estimate);

		bool shouldOpenContextMenu = false;

		ImGui.TableNextRow();
		shouldOpenContextMenu |= RenderStatusColumn(build, latestRun, isOngoing, progress);
		shouldOpenContextMenu |= RenderTextColumn(build.Owner.Name);
		shouldOpenContextMenu |= RenderRepositoryColumn(build);
		shouldOpenContextMenu |= RenderTextColumn(MakeBuildDisplayName(build));
		shouldOpenContextMenu |= RenderTextColumn(branch);
		shouldOpenContextMenu |= RenderTextColumn($"{latestRun.Status}");
		shouldOpenContextMenu |= RenderTextColumn(Clock.ToLocal(latestRun.Started).ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture));
		shouldOpenContextMenu |= RenderDurationColumn(duration);
		shouldOpenContextMenu |= RenderEstimateColumn(estimate);
		shouldOpenContextMenu |= RenderHistoryColumn(branchRuns);
		shouldOpenContextMenu |= RenderProgressColumn(isOngoing, progress);
		shouldOpenContextMenu |= RenderEtaColumn(isOngoing, eta);
		shouldOpenContextMenu |= RenderErrorsColumnIfVisible(latestRun, build, branch);
		shouldOpenContextMenu |= RenderNextUpdateColumn(build);

		return shouldOpenContextMenu;
	}

	/// <summary>
	/// How long a run has taken, how long it has left and how far through it is, against an estimate.
	/// A pending run is still queued and has not started building, so none of the time since
	/// <see cref="Run.Started"/> counts: it shows no progress and the whole estimate as its ETA.
	/// </summary>
	internal static (TimeSpan Duration, TimeSpan Eta, double Progress) MeasureRun(Run run, TimeSpan estimate)
	{
		TimeSpan duration = run.Status switch
		{
			RunStatus.Pending => TimeSpan.Zero,
			RunStatus.Running => Clock.UtcNow - run.Started,
			_ => run.Duration,
		};
		TimeSpan eta = duration < estimate ? estimate - duration : TimeSpan.Zero;
		double progress = estimate > TimeSpan.Zero ? duration.TotalSeconds / estimate.TotalSeconds : 0;
		return (duration, eta, progress);
	}

	private static bool RenderStatusColumn(Build build, Run latestRun, bool isOngoing, double progress)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			if (isOngoing)
			{
				// Show radial progress for ongoing builds with NoText option (sized to frame height)
				// The progress ring will use the theme's button hovered color
				float radius = ImGui.GetFrameHeight() / 2.0f;
				ImGuiWidgets.RadialProgressBar((float)progress, radius: radius, thickness: 0, segments: 24, ImGuiRadialProgressBarOptions.NoText);
			}
			else
			{
				// Show status color indicator for completed builds
				ImColor statusColor = IsBuildUpdating(build)
					? Palette.Basic.Cyan
					: GetStatusColor(latestRun.Status);
				ImGuiWidgets.ColorIndicator(statusColor, true);
			}
			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		return shouldOpenContextMenu;
	}

	private static bool RenderTextColumn(string text)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			ImGui.TextUnformatted(text);
			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		return shouldOpenContextMenu;
	}

	private static bool RenderRepositoryColumn(Build build)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			string displayName = MakeRepositoryDisplayName(build);

			// Add icons for repository properties (using nerd font icons)
			string icons = string.Empty;
			if (build.Repository.IsPrivate)
			{
				icons += "\uf023 "; // nf-fa-lock (private)
			}
			if (build.Repository.IsFork)
			{
				icons += "\uf126 "; // nf-fa-code_fork (fork)
			}
			if (build.Repository.IsArchived)
			{
				icons += "\uf187 "; // nf-fa-archive (archived)
			}

			ImGui.TextUnformatted(icons + displayName);
			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		return shouldOpenContextMenu;
	}

	private static bool RenderRepositoryColumn(Repository repository)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			string displayName = MakeRepositoryDisplayName(repository);

			// Add icons for repository properties (using nerd font icons)
			string icons = string.Empty;
			if (repository.IsPrivate)
			{
				icons += "\uf023 "; // nf-fa-lock (private)
			}
			if (repository.IsFork)
			{
				icons += "\uf126 "; // nf-fa-code_fork (fork)
			}
			if (repository.IsArchived)
			{
				icons += "\uf187 "; // nf-fa-archive (archived)
			}

			ImGui.TextUnformatted(icons + displayName);
			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		return shouldOpenContextMenu;
	}

	private static bool RenderDurationColumn(TimeSpan duration)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			string format = MakeDurationFormat(duration);
			ImGui.TextUnformatted(duration.ToString(format, CultureInfo.InvariantCulture));
			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		return shouldOpenContextMenu;
	}

	private static bool RenderEstimateColumn(TimeSpan estimate)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			if (estimate > TimeSpan.Zero)
			{
				string format = MakeDurationFormat(estimate);
				ImGui.TextUnformatted(estimate.ToString(format, CultureInfo.InvariantCulture));
			}
			else
			{
				ImGui.Dummy(new(1, 1));
			}

			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		return shouldOpenContextMenu;
	}

	private static bool RenderHistoryColumn(List<Run> branchRuns)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			ShowBranchHistory(branchRuns);
			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		return shouldOpenContextMenu;
	}

	private static bool RenderProgressColumn(bool isOngoing, double progress)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			if (isOngoing)
			{
				// Use radial progress bar sized to frame height with no text
				float radius = ImGui.GetFrameHeight() / 2.0f;
				ImGuiWidgets.RadialProgressBar((float)progress, radius: radius, thickness: 0, segments: 24, ImGuiRadialProgressBarOptions.NoText);

				// Display percentage text to the right of the radial widget
				ImGui.SameLine();
				ImGui.TextUnformatted($"{progress:P0}");
			}
			else
			{
				ImGui.Dummy(new(1, 1));
			}

			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		return shouldOpenContextMenu;
	}

	private static bool RenderEtaColumn(bool isOngoing, TimeSpan eta)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			if (isOngoing)
			{
				string format = MakeDurationFormat(eta);
				ImGui.TextUnformatted(eta > TimeSpan.Zero ? eta.ToString(format, CultureInfo.InvariantCulture) : "???");
			}
			else
			{
				ImGui.Dummy(new(1, 1));
			}

			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		return shouldOpenContextMenu;
	}

	private static bool RenderErrorsColumnIfVisible(Run latestRun, Build build, BranchName branch)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			shouldOpenContextMenu = RenderErrorsColumn(latestRun, build, branch);
		}

		return shouldOpenContextMenu;
	}

	private static bool RenderNextUpdateColumn(Build build)
	{
		bool shouldOpenContextMenu = false;
		if (ImGui.TableNextColumn())
		{
			if (BuildSyncCollection.TryGetValue(build.Id, out BuildSync? buildSync))
			{
				float progress = (float)buildSync.UpdateProgress;
				TimeSpan remaining = buildSync.TimeRemaining;

				// Use radial progress bar to show countdown to next update (sized to frame height)
				float radius = ImGui.GetFrameHeight() / 2.0f;
				ImGuiWidgets.RadialProgressBar(progress, radius: radius, thickness: 0, segments: 24, ImGuiRadialProgressBarOptions.NoText);

				// Display time remaining text to the right of the radial widget
				ImGui.SameLine();
				string label = remaining.ToString(@"m\:ss", CultureInfo.InvariantCulture);
				ImGui.TextUnformatted(label);
			}
			else
			{
				ImGui.Dummy(new(1, 1));
			}

			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		return shouldOpenContextMenu;
	}

	private static void RenderBuildBranchContextMenu(Build build, BranchName branch, Run latestRun, bool shouldOpenContextMenu)
	{
		string contextMenuId = ContextMenuId(build, branch);

		if (shouldOpenContextMenu)
		{
			ImGui.OpenPopup(contextMenuId);
		}

		// Highlight the row the open menu belongs to, so it is clear which build its actions act on.
		if (ImGui.IsPopupOpen(contextMenuId))
		{
			ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, ImGui.GetColorU32(ImGuiCol.Header));
		}

		if (ImGui.BeginPopup(contextMenuId))
		{
			RenderRepositoryContextMenuItems(build);
			RenderWorkflowContextMenuItems(build);
			RenderBranchContextMenuItems(build, branch);
			RenderLatestRunContextMenuItems(build, branch, latestRun);
			RenderRefreshContextMenuItem(build);
			ImGui.EndPopup();
		}
	}

	private static void RenderRepositoryContextMenuItems(Build build)
	{
		ImGui.SeparatorText("Repository");
		if (ImGui.MenuItem("Open Repository in Browser"))
		{
			OpenRepositoryInBrowser(build);
		}
		if (ImGui.MenuItem("Copy Repository URL"))
		{
			CopyRepositoryUrl(build);
		}
	}

	private static void RenderWorkflowContextMenuItems(Build build)
	{
		ImGui.Separator();
		ImGui.SeparatorText("Workflow");
		if (ImGui.MenuItem("Open Workflow in Browser"))
		{
			OpenWorkflowInBrowser(build);
		}
		if (ImGui.MenuItem("Copy Workflow URL"))
		{
			CopyWorkflowUrl(build);
		}
	}

	private static void RenderBranchContextMenuItems(Build build, BranchName branch)
	{
		ImGui.Separator();
		ImGui.SeparatorText("Branch");
		if (ImGui.MenuItem("Open Branch in Browser"))
		{
			OpenBranchInBrowser(build, branch);
		}
		if (ImGui.MenuItem("Copy Branch URL"))
		{
			CopyBranchUrl(build, branch);
		}
	}

	private static void RenderLatestRunContextMenuItems(Build build, BranchName branch, Run latestRun)
	{
		ImGui.Separator();
		ImGui.SeparatorText("Latest Run");
		if (ImGui.MenuItem("Open Latest Run in Browser"))
		{
			OpenRunInBrowser(latestRun);
		}
		if (ImGui.MenuItem("Copy Latest Run URL"))
		{
			CopyRunUrl(latestRun);
		}

		if (build.Owner.BuildProvider is GitHub gitHubProvider)
		{
			RenderGitHubApiContextMenuItems(gitHubProvider, build, branch, latestRun);
		}
	}

	private static void RenderGitHubApiContextMenuItems(GitHub gitHubProvider, Build build, BranchName branch, Run latestRun)
	{
		ImGui.Separator();
		if (!latestRun.IsOngoing && ImGui.MenuItem("Re-run Latest Workflow"))
		{
			RerunLatestWorkflow(gitHubProvider, latestRun, build);
		}
		if (latestRun.IsOngoing && ImGui.MenuItem("Cancel Running Workflow"))
		{
			CancelRunningWorkflow(gitHubProvider, latestRun, build);
		}
		if (ImGui.MenuItem("Trigger Workflow on Branch"))
		{
			TriggerWorkflowOnBranch(gitHubProvider, build, branch);
		}
	}

	private static void RenderRefreshContextMenuItem(Build build)
	{
		ImGui.Separator();
		if (ImGui.MenuItem("Refresh Build Data"))
		{
			RefreshBuildData(build);
		}
	}

	private static void OpenRepositoryInBrowser(Build build)
	{
		if (build.Owner.BuildProvider is GitHub)
		{
			OpenUrl(GetRepositoryUrl(build));
		}
	}

	private static void CopyRepositoryUrl(Build build)
	{
		if (build.Owner.BuildProvider is GitHub)
		{
			ImGui.SetClipboardText(GetRepositoryUrl(build));
		}
	}

	private static void OpenWorkflowInBrowser(Build build)
	{
		if (build.Owner.BuildProvider is GitHub)
		{
			OpenUrl(GetWorkflowUrl(build));
		}
	}

	private static void CopyWorkflowUrl(Build build)
	{
		if (build.Owner.BuildProvider is GitHub)
		{
			ImGui.SetClipboardText(GetWorkflowUrl(build));
		}
	}

	private static void OpenBranchInBrowser(Build build, BranchName branch)
	{
		if (build.Owner.BuildProvider is GitHub)
		{
			OpenUrl(GetBranchUrl(build, branch));
		}
	}

	private static void CopyBranchUrl(Build build, BranchName branch)
	{
		if (build.Owner.BuildProvider is GitHub)
		{
			ImGui.SetClipboardText(GetBranchUrl(build, branch));
		}
	}

	private static void OpenRunInBrowser(Run run)
	{
		if (run.Owner.BuildProvider is GitHub)
		{
			OpenUrl(GetRunUrl(run));
		}
	}

	private static void CopyRunUrl(Run run)
	{
		if (run.Owner.BuildProvider is GitHub)
		{
			ImGui.SetClipboardText(GetRunUrl(run));
		}
	}

	private static string GetRepositoryUrl(Build build) => $"https://github.com/{build.Owner.Name}/{build.Repository.Name}";

	private static string GetWorkflowUrl(Build build) => $"https://github.com/{build.Owner.Name}/{build.Repository.Name}/actions/workflows/{build.Id}";

	/// <summary>
	/// Escapes each segment of the branch name and keeps its <c>/</c> separators, so a <c>#</c> or
	/// <c>%</c> in the name stays part of the path rather than starting a fragment or an escape.
	/// </summary>
	internal static string GetBranchUrl(Build build, BranchName branch) =>
		$"https://github.com/{build.Owner.Name}/{build.Repository.Name}/tree/{string.Join('/', branch.ToString().Split('/').Select(Uri.EscapeDataString))}";

	private static string GetRunUrl(Run run) => $"https://github.com/{run.Owner.Name}/{run.Repository.Name}/actions/runs/{run.Id}";

	internal static void RefreshBuildData(Build build)
	{
		// Queue the build for immediate update
		if (BuildSyncCollection.TryGetValue(build.Id, out BuildSync? buildSync))
		{
			buildSync.ForceUpdate();
		}
	}

	private static void RerunLatestWorkflow(GitHub gitHubProvider, Run latestRun, Build build) =>
		ExecuteGitHubApiAction(async () => await gitHubProvider.RerunWorkflowAsync(latestRun).ConfigureAwait(false), build);

	private static void CancelRunningWorkflow(GitHub gitHubProvider, Run latestRun, Build build) =>
		ExecuteGitHubApiAction(async () => await gitHubProvider.CancelWorkflowAsync(latestRun).ConfigureAwait(false), build);

	private static void TriggerWorkflowOnBranch(GitHub gitHubProvider, Build build, BranchName branch) =>
		ExecuteGitHubApiAction(async () => await gitHubProvider.TriggerWorkflowAsync(build, branch).ConfigureAwait(false), build);

	private static void ExecuteGitHubApiAction(Func<Task<bool>> apiAction, Build build)
	{
		_ = Task.Run(async () =>
		{
			try
			{
				bool success = await apiAction().ConfigureAwait(false);
				if (success)
				{
					// Trigger immediate refresh of the build data
					RefreshBuildData(build);
				}
			}
			// Fire-and-forget task must catch all exceptions to prevent unobserved task exceptions
#pragma warning disable CA1031
			catch (Exception ex)
#pragma warning restore CA1031
			{
				Log.Error($"GitHub API action failed: {ex.Message}");
			}
		});
	}

	private static void OpenUrl(string url)
	{
		try
		{
			// Use platform-specific command to open URL
			if (OperatingSystem.IsWindows())
			{
				Process.Start(new ProcessStartInfo
				{
					FileName = url,
					UseShellExecute = true
				});
			}
			else if (OperatingSystem.IsLinux())
			{
				// S4036: xdg-open is the standard way to open URLs on Linux
#pragma warning disable S4036
				Process.Start("xdg-open", url);
#pragma warning restore S4036
			}
			else if (OperatingSystem.IsMacOS())
			{
				// S4036: open is the standard way to open URLs on macOS
#pragma warning disable S4036
				Process.Start("open", url);
#pragma warning restore S4036
			}
		}
#pragma warning disable CA1031 // Do not catch general exception types
		catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or PlatformNotSupportedException)
#pragma warning restore CA1031 // Do not catch general exception types
		{
			Console.WriteLine($"Failed to open URL '{url}': {ex.Message}");
		}
	}

	internal static bool RenderErrorsColumn(Run run, Build build, BranchName branch)
	{
		if (run.Errors.Count == 0)
		{
			ImGui.Dummy(new(1, 1));
			return ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		string errorSummary = string.Join("; ", run.Errors);
		float columnWidth = ImGui.GetColumnWidth();

		// Calculate how much text fits in the column
		System.Numerics.Vector2 textSize = ImGui.CalcTextSize(errorSummary);
		string displayText = errorSummary;
		if (textSize.X > columnWidth - 10)
		{
			// Ellipsize the text
			const string ellipsis = "...";
			float ellipsisWidth = ImGui.CalcTextSize(ellipsis).X;
			float availableWidth = columnWidth - ellipsisWidth - 10;

			int charCount = 0;
			float currentWidth = 0;
			foreach (char c in errorSummary)
			{
				float charWidth = ImGui.CalcTextSize(c.ToString()).X;
				if (currentWidth + charWidth > availableWidth)
				{
					break;
				}
				currentWidth += charWidth;
				charCount++;
			}
			displayText = errorSummary[..charCount] + ellipsis;
		}

		bool shouldOpenContextMenu = false;

		// Make the text clickable (use run ID for unique widget ID)
		using (new ScopedTextColor(Palette.Basic.Red))
		{
			if (ImGui.Selectable($"{displayText}##{run.Id}"))
			{
				string fullErrorText = $"Build: {build.Name}\nBranch: {branch}\n\nErrors:\n" + string.Join("\n\n", run.Errors);
				CurrentErrorDetails = fullErrorText;
				ErrorDetailsPopup.Open(
					Strings.ErrorDetails,
					CurrentErrorDetails,
					new Dictionary<string, Action?>
					{
						{ Strings.OK, null }
					},
					ImGuiPopups.PromptTextLayoutType.Wrapped,
					// A zero height lets the popup fit its text rather than pad a short list out.
					new System.Numerics.Vector2(600, 0));
			}

			// Named so a UI test can open the error details the way a user does. Free when no probe
			// is installed, which is every run outside the tests.
			ImGuiProbes.MarkItem("Errors", run.Id.ToString());
			shouldOpenContextMenu = ImGui.IsItemClicked(ImGuiMouseButton.Right);
		}

		// Show tooltip on hover
		if (ImGui.IsItemHovered())
		{
			Tooltip.Show(errorSummary);
		}

		return shouldOpenContextMenu;
	}

	private static bool IsBuildUpdating(Build build)
	{
		string buildKey = BuildRequestKey(build);
		return ActiveRequests.Keys.Any(k => IsRequestForBuild(k, buildKey));
	}

	/// <summary>
	/// The popup ID of a build's row on one branch. It is keyed on the build's id, not its name,
	/// because two workflows can share a display name; with the name both rows opened one menu that
	/// listed every section twice (ktsu-dev/BuildMonitor#376). Provider and owner are included
	/// because Azure DevOps definition ids repeat across projects.
	/// </summary>
	internal static string ContextMenuId(Build build, BranchName branch) =>
		$"ContextMenu_{build.Repository.Owner.BuildProvider.Name}_{build.Owner.Name}_{build.Repository.Name}_{build.Id}_{branch}";

	/// <summary>
	/// The in-flight request key of a build's poll; a run's poll appends <c>/{run.Name}</c>. It is
	/// keyed on the build's id so that polling one of two same-named workflows doesn't mark the other
	/// as updating (ktsu-dev/BuildMonitor#376).
	/// </summary>
	internal static string BuildRequestKey(Build build) =>
		$"{build.Repository.Owner.BuildProvider.Name}/{build.Owner.Name}/{build.Repository.Name}/{build.Id}";

	/// <summary>
	/// Whether a request key is the build's own poll or one of its runs' polls. Request keys end in
	/// <c>/{build.Id}</c> or <c>/{build.Id}/{run.Name}</c>, so the build key has to match a whole
	/// segment: a bare prefix test let a build named <c>Build</c> light up while
	/// <c>Build and Release</c> was being polled.
	/// </summary>
	internal static bool IsRequestForBuild(string requestKey, string buildKey) =>
		string.Equals(requestKey, buildKey, StringComparison.Ordinal) || requestKey.StartsWithOrdinal(buildKey + "/");

	/// <summary>
	/// The indicator colour for a run's status. A canceled run is neither a failure nor a run still
	/// waiting to start, so it gets its own neutral colour rather than sharing red with
	/// <see cref="RunStatus.Failure"/> or gray with <see cref="RunStatus.Pending"/>.
	/// </summary>
	internal static ImColor GetStatusColor(RunStatus status)
	{
		return status switch
		{
			RunStatus.Pending => Palette.Neutral.Gray,
			RunStatus.Running => Palette.Basic.Yellow,
			RunStatus.Canceled => Palette.Neutral.DarkGray,
			RunStatus.Success => Palette.Basic.Green,
			RunStatus.Failure => Palette.Basic.Red,
			_ => Palette.Neutral.Gray,
		};
	}

	private static ImColor GetProviderStatusColor(ProviderStatus status)
	{
		return status switch
		{
			ProviderStatus.OK => Palette.Basic.Green,
			ProviderStatus.RateLimited => Palette.Basic.Yellow,
			ProviderStatus.AuthFailed => Palette.Basic.Red,
			ProviderStatus.Error => Palette.Basic.Magenta,
			_ => Palette.Neutral.Gray,
		};
	}

	private static string GetProviderStatusLabel(ProviderStatus status)
	{
		return status switch
		{
			ProviderStatus.OK => Strings.OK,
			ProviderStatus.RateLimited => Strings.RateLimited,
			ProviderStatus.AuthFailed => Strings.AuthFailed,
			ProviderStatus.Error => Strings.ConnectionError,
			_ => Strings.Status,
		};
	}

	internal static void RenderProviderStatusBar()
	{
		foreach ((BuildProviderName _, BuildProvider? provider) in AppData.BuildProviders)
		{
			ImGuiWidgets.ColorIndicator(GetProviderStatusColor(provider.Status), true);
			ImGui.SameLine();

			// Build status text with rate limit info if available
			string statusText = $"{provider.Name}: {GetProviderStatusLabel(provider.Status)}";
			if (provider.RateLimitDisplay != null)
			{
				statusText += $" [{provider.RateLimitDisplay}]";
			}
			ImGui.TextUnformatted(statusText);

			// Show detailed tooltip with status message and rate limit details
			if (ImGui.IsItemHovered())
			{
				string? tooltip = BuildProviderTooltip(provider);
				if (!string.IsNullOrEmpty(tooltip))
				{
					Tooltip.Show(tooltip);
				}
			}

			ImGui.SameLine();
			ImGui.Spacing();
			ImGui.SameLine();
		}
		ImGui.NewLine();
	}

	private static string? BuildProviderTooltip(BuildProvider provider)
	{
		List<string> lines = [];

		if (!string.IsNullOrEmpty(provider.StatusMessage))
		{
			lines.Add(provider.StatusMessage);
		}

		if (provider.RateLimitDetailedStatus != null)
		{
			lines.Add(provider.RateLimitDetailedStatus);
		}

		return lines.Count > 0 ? string.Join("\n", lines) : null;
	}

	private static async Task UpdateAsync()
	{
		if (!ProviderRefreshTimer.IsRunning || ProviderRefreshTimer.Elapsed.TotalSeconds >= ProviderRefreshTimeout)
		{
			// Gather all owners across all providers, skipping providers with low budget
			// Discovery operations are low priority and should be skipped when budget is constrained
			List<(BuildProvider Provider, Owner Owner)> allOwners = [];
			foreach ((BuildProviderName _, BuildProvider? provider) in AppData.BuildProviders)
			{
				// Skip discovery for providers in low budget mode
				if (provider.IsLowBudget)
				{
					Log.Info($"{provider.Name}: Skipping discovery due to low budget ({provider.BudgetPercentage:P0} remaining)");
					continue;
				}

				foreach ((OwnerName _, Owner? owner) in provider.Owners)
				{
					allOwners.Add((provider, owner));
				}
			}

			// Update repositories concurrently (semaphore limits per-provider concurrency)
			// Each owner is guarded so one that fails does not fault the batch, which would skip the
			// ProviderRefreshTimer restart below and re-run discovery straight away (ktsu-dev/BuildMonitor#299).
			await SyncGuard.RunAllAsync(allOwners, x => x.Provider.UpdateRepositoriesAsync(x.Owner), x => $"{x.Provider.Name}: repository discovery for {x.Owner.Name}").ConfigureAwait(false);

			// Gather all repositories across all owners
			List<(BuildProvider Provider, Repository Repository)> allRepositories = [];
			foreach ((BuildProvider provider, Owner owner) in allOwners)
			{
				foreach ((RepositoryId _, Repository? repository) in owner.Repositories)
				{
					allRepositories.Add((provider, repository));
				}
			}

			// Update builds concurrently (semaphore limits per-provider concurrency)
			// Each repository is guarded for the same reason as each owner above.
			await SyncGuard.RunAllAsync(allRepositories, async x =>
			{
				await x.Provider.UpdateBuildsAsync(x.Repository).ConfigureAwait(false);

				// Add new builds to sync collection
				foreach ((BuildId _, Build? build) in x.Repository.Builds)
				{
					TrackBuild(build);
				}
			}, x => $"{x.Provider.Name}: build discovery for {x.Repository.Owner.Name}/{x.Repository.Name}").ConfigureAwait(false);

			ProviderRefreshTimer.Restart();
		}

		// Update builds and runs concurrently
		await Task.WhenAll(
			UpdateBuildsAsync(),
			UpdateRunsAsync()
		).ConfigureAwait(false);

		PruneOrphanedAndCompletedSyncs();
	}

	/// <summary>
	/// Gives a discovered build a sync, replacing one that holds a different instance of the same build.
	/// </summary>
	/// <remarks>
	/// A repository archived and then unarchived in one session is discovered again as new objects with
	/// the same ids. Keeping the existing sync left it polling the detached copy while the build on screen
	/// never updated (ktsu-dev/BuildMonitor#312).
	/// </remarks>
	/// <param name="build">The build discovery found.</param>
	internal static void TrackBuild(Build build) =>
		BuildSyncCollection.AddOrUpdate(
			build.Id,
			_ => new() { Build = build },
			(_, existing) => ReferenceEquals(existing.Build, build) ? existing : new() { Build = build });

	internal static void PruneOrphanedAndCompletedSyncs()
	{
		// Prune orphaned build syncs (builds that no longer exist in their repository)
		List<KeyValuePair<BuildId, BuildSync>> orphanedBuildSyncs = [.. BuildSyncCollection.Where(b => b.Value.IsOrphaned)];
		foreach ((BuildId? buildId, BuildSync? _) in orphanedBuildSyncs)
		{
			_ = BuildSyncCollection.Remove(buildId, out _);
			Log.Info($"Pruned orphaned build sync: {buildId}");
		}

		// Prune orphaned and completed run syncs
		List<KeyValuePair<RunId, RunSync>> runSyncsToRemove = [.. RunSyncCollection.Where(b => b.Value.IsOrphaned || !b.Value.Run.IsOngoing)];
		foreach ((RunId? runId, RunSync? runSync) in runSyncsToRemove)
		{
			_ = RunSyncCollection.Remove(runId, out _);
			if (runSync.IsOrphaned)
			{
				Log.Info($"Pruned orphaned run sync: {runId}");
			}
		}
	}

	/// <summary>
	/// Picks the runs to poll this tick: those due, within their provider's budget, most urgent first.
	/// </summary>
	/// <remarks>
	/// The column filters only choose what the table shows, so they play no part here. Polling only the
	/// runs the filters showed froze a hidden run's status, which clearing the filter then revealed
	/// stale (ktsu-dev/BuildMonitor#318). The provider's <see cref="BuildProvider.MaxAllowedPriority"/>
	/// is what limits the request volume.
	/// </remarks>
	/// <param name="runSyncs">The tracked runs.</param>
	/// <returns>The runs to poll, in the order to poll them.</returns>
	internal static List<KeyValuePair<RunId, RunSync>> SelectRunsToPoll(IEnumerable<KeyValuePair<RunId, RunSync>> runSyncs) =>
		[.. runSyncs
			.Where(r => r.Value.ShouldUpdate)
			.Where(r => r.Value.Priority <= r.Value.Run.Owner.BuildProvider.MaxAllowedPriority)
			.OrderBy(r => r.Value.Priority)];

	/// <summary>
	/// Picks the builds to poll this tick: those due, within their provider's budget, most urgent first.
	/// </summary>
	/// <remarks>
	/// The column filters only choose what the table shows, so they play no part here. The Status filter
	/// reads each branch's latest run, which only polling finds, so gating polling on it meant a build
	/// hidden under a "failure" filter was never polled again and its next failure never appeared
	/// (ktsu-dev/BuildMonitor#318). The provider's <see cref="BuildProvider.MaxAllowedPriority"/> is what
	/// limits the request volume.
	/// </remarks>
	/// <param name="buildSyncs">The tracked builds.</param>
	/// <returns>The builds to poll, in the order to poll them.</returns>
	internal static List<KeyValuePair<BuildId, BuildSync>> SelectBuildsToPoll(IEnumerable<KeyValuePair<BuildId, BuildSync>> buildSyncs) =>
		[.. buildSyncs
			.Where(b => b.Value.ShouldUpdate)
			.Where(b => b.Value.Priority <= b.Value.Build.Owner.BuildProvider.MaxAllowedPriority)
			.OrderBy(b => b.Value.Priority)];

	internal static async Task UpdateRunsAsync()
	{
		List<KeyValuePair<RunId, RunSync>> runSyncs = SelectRunsToPoll(RunSyncCollection);

		// Update all runs concurrently (semaphore limits per-provider concurrency)
		await Task.WhenAll(runSyncs.Select(kvp => kvp.Value.UpdateAsync())).ConfigureAwait(false);
	}

	internal static async Task UpdateBuildsAsync()
	{
		List<KeyValuePair<BuildId, BuildSync>> buildSyncs = SelectBuildsToPoll(BuildSyncCollection);
		if (buildSyncs.Count > 0)
		{
			Log.Debug($"UpdateBuilds: polling {buildSyncs.Count} builds");
		}

		// Update all builds concurrently (semaphore limits per-provider concurrency)
		await Task.WhenAll(buildSyncs.Select(kvp => kvp.Value.UpdateAsync())).ConfigureAwait(false);
	}

	private static void OnAppMenu()
	{
		if (ImGui.BeginMenu(Strings.File))
		{
			if (ImGui.MenuItem(Strings.ClearData))
			{
				ClearData();
			}

			ImGui.Separator();

			if (ImGui.MenuItem(Strings.Exit))
			{
				ImGuiApp.Stop();
			}

			ImGui.EndMenu();
		}

		if (ImGui.BeginMenu(Strings.Providers))
		{
			lock (SyncLock)
			{
				foreach ((BuildProviderName _, BuildProvider? provider) in AppData.BuildProviders)
				{
					provider.ShowMenu();
				}
			}

			ImGui.EndMenu();
		}
	}

	internal static void QueueSaveAppData() => ShouldSaveAppData = true;

	private static void ClearData()
	{
		BuildSyncCollection.Clear();
		RunSyncCollection.Clear();

		foreach ((BuildProviderName _, BuildProvider? provider) in AppData.BuildProviders)
		{
			provider.ClearData();
		}

		QueueSaveAppData();
	}

	private static void SaveSettingsIfRequired()
	{
		if (ShouldSaveAppData)
		{
			AppData.Save();
			ShouldSaveAppData = false;
		}
	}

	private static void ShowPopupsIfRequired() => _ = ErrorDetailsPopup.ShowIfOpen();

	internal static async Task MakeRequestAsync(string name, Func<Task> action)
	{
		_ = ActiveRequests.AddOrUpdate(name, 1, (_, count) => count + 1);
		try
		{
			await action.Invoke().ConfigureAwait(false);
		}
		finally
		{
			ReleaseRequest(name);
		}
	}

	private static void ReleaseRequest(string name)
	{
		// Compare-and-swap, so a request starting under the same key between the read and the write
		// is never lost: the last one to finish is the one that removes the key.
		while (ActiveRequests.TryGetValue(name, out int count))
		{
			bool released = count <= 1
				? ActiveRequests.TryRemove(KeyValuePair.Create(name, count))
				: ActiveRequests.TryUpdate(name, count - 1, count);

			if (released)
			{
				return;
			}
		}
	}
}
