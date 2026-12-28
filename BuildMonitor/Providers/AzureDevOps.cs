// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor;

using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using ktsu.Extensions;
using ktsu.Semantics.Strings;
using Microsoft.TeamFoundation.Build.WebApi;
using Microsoft.TeamFoundation.Core.WebApi;
using Microsoft.VisualStudio.Services.Common;
using Microsoft.VisualStudio.Services.WebApi;

internal sealed class AzureDevOps : BuildProvider
{
	internal static BuildProviderName BuildProviderName => nameof(AzureDevOps).As<BuildProviderName>();
	internal override BuildProviderName Name => BuildProviderName;

	private CredentialedSessionCache<AzureDevOpsSession> Sessions { get; }
	private bool ShouldDiscoverProjects { get; set; }

	/// <summary>
	/// Initializes a new instance of the <see cref="AzureDevOps"/> class that connects to dev.azure.com.
	/// </summary>
	public AzureDevOps() : this(CreateSession) { }

	/// <summary>
	/// Initializes a new instance of the <see cref="AzureDevOps"/> class with its own session factory,
	/// which is how a test stands in for a connection that dev.azure.com refuses.
	/// </summary>
	/// <param name="createSession">Builds a session from an organization name and a token.</param>
	internal AzureDevOps(Func<string, string, AzureDevOpsSession> createSession) =>
		Sessions = new(createSession);

	/// <summary>
	/// A connection to an Azure DevOps organization together with the clients built from it.
	/// </summary>
	/// <remarks>
	/// The clients are bound to the connection that made them, so they are kept and replaced as one
	/// value. A caller holds the session it was handed for the whole of its request, which is what
	/// keeps a rebuild behind it from nulling a client it is about to use.
	/// </remarks>
	internal sealed class AzureDevOpsSession : IDisposable
	{
		private VssConnection Connection { get; }

		/// <summary>
		/// Gets the client used to enumerate the organization's projects.
		/// </summary>
		internal ProjectHttpClient ProjectClient { get; }

		/// <summary>
		/// Gets the client used to read build definitions, builds and runs.
		/// </summary>
		internal BuildHttpClient BuildClient { get; }

		/// <summary>
		/// Initializes a new instance of the <see cref="AzureDevOpsSession"/> class.
		/// </summary>
		/// <param name="connection">The connection the session owns and disposes.</param>
		internal AzureDevOpsSession(VssConnection connection)
		{
			Connection = connection;
			ProjectClient = connection.GetClient<ProjectHttpClient>();
			BuildClient = connection.GetClient<BuildHttpClient>();
		}

		/// <summary>
		/// Disposes the underlying connection.
		/// </summary>
		public void Dispose() => Connection.Dispose();
	}

	private static AzureDevOpsSession CreateSession(string accountId, string token)
	{
		Uri collectionUri = new($"https://dev.azure.com/{accountId}");
		VssBasicCredential credentials = new(string.Empty, token);
		return new(new VssConnection(collectionUri, credentials));
	}

	/// <summary>
	/// Leases the session for the current credentials, or returns <see langword="null"/> when there are
	/// none or the connection could not be built.
	/// </summary>
	/// <remarks>
	/// Callers keep the session in a local rather than reading it again, and hold the lease with
	/// <see langword="using"/> for the whole of their request. Re-reading is what let a rebuild on
	/// another thread null a client between a caller's null check and its use, and holding the lease
	/// is what keeps that rebuild from disposing the connection underneath the request.
	/// </remarks>
	/// <param name="session">The leased session, or <see langword="null"/>.</param>
	/// <returns>The lease, or <see langword="null"/>.</returns>
	internal CredentialedSessionCache<AzureDevOpsSession>.Lease? EnsureAzureDevOpsClients(out AzureDevOpsSession? session)
	{
		session = null;
		string accountId = AccountId.ToString();
		string token = Token.ToString();
		if (string.IsNullOrEmpty(accountId) || string.IsNullOrEmpty(token))
		{
			return null;
		}

		try
		{
			return Sessions.Get(accountId, token, out session);
		}
		catch (VssUnauthorizedException ex)
		{
			// Building the clients authenticates, so a rejected token surfaces here rather than as a
			// 401 from a request. VssUnauthorizedException is not a VssServiceException, and letting it
			// escape faulted the whole update loop (ktsu-dev/BuildMonitor#305).
			Log.Error($"{Name}: Unauthorized while connecting to '{accountId}' - {ex.Message}");
			OnAuthenticationFailure();
			return null;
		}
		catch (VssServiceException ex)
		{
			SetStatus(ProviderStatus.Error, $"{Strings.ConnectionErrorMessage} {ex.Message}");
			return null;
		}
		catch (UriFormatException ex)
		{
			SetStatus(ProviderStatus.Error, $"Invalid organization name: {ex.Message}");
			return null;
		}
	}

	internal override void ShowMenu()
	{
		if (Hexa.NET.ImGui.ImGui.BeginMenu(Name))
		{
			if (Hexa.NET.ImGui.ImGui.MenuItem(Strings.SetCredentials))
			{
				// Trigger credentials popup via base class mechanism
				TriggerCredentialsPopup();
			}

			if (Hexa.NET.ImGui.ImGui.MenuItem(Strings.DiscoverAllProjects))
			{
				ShouldDiscoverProjects = true;
			}

			if (Hexa.NET.ImGui.ImGui.MenuItem(Strings.AddOwner))
			{
				TriggerAddOwnerPopup();
			}

			Hexa.NET.ImGui.ImGui.EndMenu();
		}
	}

	internal override void Tick()
	{
		base.Tick();

		if (ShouldDiscoverProjects)
		{
			ShouldDiscoverProjects = false;
			_ = DiscoverProjectsAsync().ContinueWith(t =>
			{
				if (t.IsFaulted)
				{
					Log.Error($"Azure DevOps: Project discovery failed: {t.Exception?.InnerException?.Message ?? t.Exception?.Message}");
				}
			}, TaskScheduler.Default);
		}
	}

	internal async Task DiscoverProjectsAsync()
	{
		if (AccountId.IsEmpty() || Token.IsEmpty())
		{
			Log.Warning($"{Name}: DiscoverProjectsAsync skipped - AccountId or Token is empty");
			return;
		}

		using CredentialedSessionCache<AzureDevOpsSession>.Lease? lease = EnsureAzureDevOpsClients(out AzureDevOpsSession? session);
		if (session == null)
		{
			Log.Warning($"{Name}: DiscoverProjectsAsync skipped - no Azure DevOps session after credential update");
			return;
		}

		Log.Info($"{Name}: Discovering projects for organization '{AccountId}'");
		await MakeAzureDevOpsRequestAsync($"{Name}/discover",
			() => AddDiscoveredProjectsAsync(token => session.ProjectClient.GetProjects(continuationToken: token))).ConfigureAwait(false);
	}

	/// <summary>
	/// Adds an owner, and its project's repository entry, for every project in the organization,
	/// reading every page of the project list.
	/// </summary>
	/// <param name="getPage">Fetches the page a continuation token names, or the first page for <see langword="null"/>.</param>
	/// <returns>A task that completes when every project has been added.</returns>
	internal async Task AddDiscoveredProjectsAsync(Func<string?, Task<IPagedList<TeamProjectReference>>> getPage)
	{
		List<TeamProjectReference> projects = await ListAllProjectsAsync(getPage).ConfigureAwait(false);

		foreach (TeamProjectReference? project in projects)
		{
			OwnerName ownerName = project.Name.As<OwnerName>();
			if (Owners.TryAdd(ownerName, CreateOwner(ownerName)))
			{
				Log.Info($"{Name}: Discovered new project '{project.Name}' (ID: {project.Id})");
				BuildMonitor.QueueSaveAppData();
			}

			// Always ensure repository entry exists for this project
			Owner owner = Owners[ownerName];
			RepositoryId repositoryId = project.Id.ToString().As<RepositoryId>();
			RepositoryName repositoryName = project.Name.As<RepositoryName>();
			_ = TrackProject(owner, repositoryId, repositoryName);
		}
		Log.Info($"{Name}: DiscoverProjects found {projects.Count} project(s)");
	}

	internal override async Task UpdateRepositoriesAsync(Owner owner)
	{
		if (AccountId.IsEmpty() || Token.IsEmpty())
		{
			Log.Warning($"{Name}: UpdateRepositoriesAsync skipped for owner '{owner.Name}' - AccountId or Token is empty");
			return;
		}

		using CredentialedSessionCache<AzureDevOpsSession>.Lease? lease = EnsureAzureDevOpsClients(out AzureDevOpsSession? session);
		if (session == null)
		{
			Log.Warning($"{Name}: UpdateRepositoriesAsync skipped for owner '{owner.Name}' - no Azure DevOps session");
			return;
		}

		Log.Debug($"{Name}: UpdateRepositoriesAsync for owner '{owner.Name}'");
		// In Azure DevOps, projects are the top-level containers, and the owner name names one
		await MakeAzureDevOpsRequestAsync($"{Name}/{owner.Name}",
			() => UpdateOwnerProjectAsync(owner, () => session.ProjectClient.GetProject(owner.Name.ToString()))).ConfigureAwait(false);
	}

	/// <summary>
	/// Looks up the project an owner names and records it as the owner's repository, or reports
	/// the project as not found. It asks for that one project rather than listing the
	/// organization's projects to find it: the list is paged, so a project past the first page was
	/// reported missing (ktsu-dev/BuildMonitor#321).
	/// </summary>
	/// <param name="owner">The owner whose project to look up.</param>
	/// <param name="getProject">Fetches the owner's project by name.</param>
	/// <returns>A task that completes when the owner's repository is recorded or the error reported.</returns>
	internal async Task UpdateOwnerProjectAsync(Owner owner, Func<Task<TeamProject>> getProject)
	{
		TeamProject? project = await FindProjectAsync(getProject).ConfigureAwait(false);

		if (project == null)
		{
			Log.Warning($"{Name}: Project '{owner.Name}' not found in organization '{AccountId}'");
			ReportProjectNotFound(owner.Name);
			return;
		}

		RepositoryId repositoryId = project.Id.ToString().As<RepositoryId>();
		RepositoryName repositoryName = project.Name.As<RepositoryName>();

		_ = TrackProject(owner, repositoryId, repositoryName);
	}

	internal override async Task UpdateBuildsAsync(Repository repository)
	{
		if (AccountId.IsEmpty() || Token.IsEmpty())
		{
			Log.Warning($"{Name}: UpdateBuildsAsync skipped for '{repository.Owner.Name}/{repository.Name}' - AccountId or Token is empty");
			return;
		}

		using CredentialedSessionCache<AzureDevOpsSession>.Lease? lease = EnsureAzureDevOpsClients(out AzureDevOpsSession? session);
		if (session == null)
		{
			Log.Warning($"{Name}: UpdateBuildsAsync skipped for '{repository.Owner.Name}/{repository.Name}' - no Azure DevOps session");
			return;
		}

		Log.Debug($"{Name}: UpdateBuildsAsync for '{repository.Owner.Name}/{repository.Name}'");
		await MakeAzureDevOpsRequestAsync($"{Name}/{repository.Owner.Name}/{repository.Name}", async () =>
		{
			List<BuildDefinitionReference> definitions = await session.BuildClient.GetDefinitionsAsync(repository.Owner.Name).ConfigureAwait(false);
			Log.Info($"{Name}: Found {definitions.Count} build definition(s) for '{repository.Owner.Name}/{repository.Name}'");
			foreach (BuildDefinitionReference? definition in definitions)
			{
				BuildName buildName = definition.Name.As<BuildName>();
				BuildId buildId = definition.Id.ToString(CultureInfo.InvariantCulture).As<BuildId>();

				// Get existing build or create new one
				bool isNew = false;
				Build build = repository.Builds.GetOrAdd(buildId, _ =>
				{
					isNew = true;
					return repository.CreateBuild(buildName, buildId);
				});

				// Update name if it changed (e.g., build definition renamed)
				bool hasChanges = false;
				if (build.Name != buildName)
				{
					build.Name = buildName;
					hasChanges = true;
				}

				if (isNew)
				{
					Log.Info($"{Name}: Added new build definition '{buildName}' (ID: {buildId}) for '{repository.Owner.Name}/{repository.Name}'");
				}

				if (isNew || hasChanges)
				{
					BuildMonitor.QueueSaveAppData();
				}
			}
		}).ConfigureAwait(false);
	}

	internal override async Task UpdateBuildAsync(Build build)
	{
		if (AccountId.IsEmpty() || Token.IsEmpty())
		{
			Log.Warning($"{Name}: UpdateBuildAsync skipped for '{build.Owner.Name}/{build.Repository.Name}/{build.Name}' - AccountId or Token is empty");
			return;
		}

		using CredentialedSessionCache<AzureDevOpsSession>.Lease? lease = EnsureAzureDevOpsClients(out AzureDevOpsSession? session);
		if (session == null)
		{
			Log.Warning($"{Name}: UpdateBuildAsync skipped for '{build.Owner.Name}/{build.Repository.Name}/{build.Name}' - no Azure DevOps session");
			return;
		}

		Log.Debug($"{Name}: UpdateBuildAsync for '{build.Owner.Name}/{build.Repository.Name}/{build.Name}' (definition ID: {build.Id})");
		await MakeAzureDevOpsRequestAsync($"{Name}/{build.Owner.Name}/{build.Repository.Name}/{build.Name}", async () =>
		{
			List<Microsoft.TeamFoundation.Build.WebApi.Build> builds = await session.BuildClient.GetBuildsAsync(
				build.Owner.Name,
				definitions: [int.Parse(build.Id, CultureInfo.InvariantCulture)],
				top: 10
			).ConfigureAwait(false);

			Log.Info($"{Name}: GetBuildsAsync returned {builds.Count} run(s) for '{build.Owner.Name}/{build.Repository.Name}/{build.Name}'");
			foreach (Microsoft.TeamFoundation.Build.WebApi.Build? azureBuild in builds)
			{
				RunId runId = azureBuild.Id.ToString(CultureInfo.InvariantCulture).As<RunId>();
				RunName runName = $"{azureBuild.BuildNumber}".As<RunName>();
				Log.Debug($"{Name}: Processing run '{runName}' (ID: {runId}, Status: {azureBuild.Status}, Result: {azureBuild.Result}, Branch: {azureBuild.SourceBranch})");
				Run run = build.Runs.GetOrCreate(runId, build.CreateRun(runName, runId));
				UpdateRunFromBuild(run, azureBuild);
			}
		}).ConfigureAwait(false);
	}

	internal override async Task UpdateRunAsync(Run run)
	{
		if (AccountId.IsEmpty() || Token.IsEmpty())
		{
			Log.Warning($"{Name}: UpdateRunAsync skipped for run '{run.Name}' - AccountId or Token is empty");
			return;
		}

		using CredentialedSessionCache<AzureDevOpsSession>.Lease? lease = EnsureAzureDevOpsClients(out AzureDevOpsSession? session);
		if (session == null)
		{
			Log.Warning($"{Name}: UpdateRunAsync skipped for run '{run.Name}' - no Azure DevOps session");
			return;
		}

		Log.Debug($"{Name}: UpdateRunAsync for run '{run.Name}' (ID: {run.Id}) in '{run.Owner.Name}/{run.Repository.Name}/{run.Build.Name}'");
		await MakeAzureDevOpsRequestAsync($"{Name}/{run.Owner.Name}/{run.Repository.Name}/{run.Build.Name}/{run.Name}", async () =>
		{
			Microsoft.TeamFoundation.Build.WebApi.Build azureBuild = await session.BuildClient.GetBuildAsync(
				run.Owner.Name,
				int.Parse(run.Id, CultureInfo.InvariantCulture)
			).ConfigureAwait(false);
			Log.Debug($"{Name}: Run '{run.Name}' updated - Status: {azureBuild.Status}, Result: {azureBuild.Result}, Branch: {azureBuild.SourceBranch}");
			UpdateRunFromBuild(run, azureBuild);
		}).ConfigureAwait(false);
	}

	private static void UpdateRunFromBuild(Run run, Microsoft.TeamFoundation.Build.WebApi.Build build)
	{
		// Use QueueTime as fallback for StartTime if not yet started
		run.Started = build.StartTime ?? build.QueueTime ?? DateTimeOffset.UtcNow;

		// For LastUpdated, use current time if not finished yet (in-progress builds)
		run.LastUpdated = build.FinishTime ?? DateTimeOffset.UtcNow;

		run.Branch = GetRunBranch(build).As<BranchName>();

		run.Status = build.Status switch
		{
			BuildStatus.NotStarted => RunStatus.Pending,
			BuildStatus.InProgress => RunStatus.Running,
			BuildStatus.Cancelling => RunStatus.Running,
			BuildStatus.Completed when build.Result == BuildResult.Succeeded => RunStatus.Success,
			BuildStatus.Completed when build.Result == BuildResult.PartiallySucceeded => RunStatus.Success,
			BuildStatus.Completed when build.Result == BuildResult.Failed => RunStatus.Failure,
			BuildStatus.Completed when build.Result == BuildResult.Canceled => RunStatus.Canceled,
			BuildStatus.Completed => RunStatus.Failure,
			_ => RunStatus.Pending,
		};

		// Clear errors if the run is no longer a failure
		if (run.Status != RunStatus.Failure && run.Errors.Count > 0)
		{
			run.Errors = [];
		}

		run.Build.UpdateFromRun(run);
		BuildMonitor.QueueSaveAppData();
	}

	/// <summary>
	/// The branch a build ran for. A pull-request validation build reports the merge ref
	/// (<c>refs/pull/&lt;id&gt;/merge</c>) as its source branch, so it is filed under the branch the
	/// pull request proposes instead, read from <c>pr.sourceBranch</c>, the way the GitHub provider files
	/// a pull-request run under its head branch (ktsu-dev/BuildMonitor#428). A pull request from a fork
	/// keeps the merge ref, so a fork's <c>main</c> cannot join the upstream <c>main</c> row.
	/// </summary>
	internal static string GetRunBranch(Microsoft.TeamFoundation.Build.WebApi.Build build)
	{
		string branch = build.SourceBranch ?? string.Empty;

		if (build.Reason == BuildReason.PullRequest
			&& build.TriggerInfo is { } triggerInfo
			&& triggerInfo.TryGetValue("pr.sourceBranch", out string? prSourceBranch)
			&& !string.IsNullOrWhiteSpace(prSourceBranch)
			&& !(triggerInfo.TryGetValue("pr.isFork", out string? isFork)
				&& bool.TryParse(isFork, out bool fromFork)
				&& fromFork))
		{
			branch = prSourceBranch;
		}

		if (branch.StartsWith("refs/heads/", StringComparison.Ordinal))
		{
			branch = branch["refs/heads/".Length..];
		}

		return branch;
	}

	/// <summary>
	/// Reads every page of an organization's project list. The Projects API returns one page (100
	/// projects by default) and a continuation token for the next, so reading only the first page
	/// left every later project undiscovered (ktsu-dev/BuildMonitor#321).
	/// </summary>
	/// <param name="getPage">Fetches the page a continuation token names, or the first page for <see langword="null"/>.</param>
	/// <returns>The projects of every page, in order.</returns>
	internal static async Task<List<TeamProjectReference>> ListAllProjectsAsync(Func<string?, Task<IPagedList<TeamProjectReference>>> getPage)
	{
		List<TeamProjectReference> projects = [];
		HashSet<string> seenTokens = new(StringComparer.Ordinal);
		string? continuationToken = null;
		do
		{
			IPagedList<TeamProjectReference> page = await getPage(continuationToken).ConfigureAwait(false);
			projects.AddRange(page);
			continuationToken = page.ContinuationToken;
		}
		// A token seen before would read the same pages again, forever
		while (!string.IsNullOrEmpty(continuationToken) && seenTokens.Add(continuationToken));

		return projects;
	}

	/// <summary>
	/// Looks up one project, treating a project that does not exist as <see langword="null"/>
	/// rather than as a request failure, so the owner shows the "not found" error.
	/// </summary>
	/// <param name="getProject">Fetches the project by name or id.</param>
	/// <returns>The project, or <see langword="null"/> when the organization has no such project.</returns>
	internal static async Task<TeamProject?> FindProjectAsync(Func<Task<TeamProject>> getProject)
	{
		try
		{
			return await getProject().ConfigureAwait(false);
		}
		catch (ProjectDoesNotExistWithNameException)
		{
			return null;
		}
		catch (ProjectDoesNotExistException)
		{
			return null;
		}
		catch (VssServiceResponseException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
		{
			return null;
		}
	}

	/// <summary>
	/// Records a project as its owner's repository: adds it when it is new, and otherwise takes the
	/// project's current name. Projects are keyed by id, so a renamed project comes back to its
	/// existing entry, and without the name sync it would keep its old name (ktsu-dev/BuildMonitor#320).
	/// </summary>
	/// <param name="owner">The owner the project belongs to.</param>
	/// <param name="repositoryId">The project's id.</param>
	/// <param name="repositoryName">The project's current name.</param>
	/// <returns>The owner's repository for the project.</returns>
	internal Repository TrackProject(Owner owner, RepositoryId repositoryId, RepositoryName repositoryName)
	{
		Repository created = owner.CreateRepository(repositoryName, repositoryId);
		if (owner.Repositories.TryAdd(repositoryId, created))
		{
			Log.Info($"{Name}: Added repository '{repositoryName}' (ID: {repositoryId}) for owner '{owner.Name}'");
			BuildMonitor.QueueSaveAppData();
			return created;
		}

		Repository repository = owner.Repositories[repositoryId];
		if (repository.UpdateName(repositoryName))
		{
			Log.Info($"{Name}: Project {repositoryId} renamed to '{repositoryName}' for owner '{owner.Name}'");
			BuildMonitor.QueueSaveAppData();
		}

		return repository;
	}

	internal void ReportProjectNotFound(OwnerName ownerName) =>
		SetStatus(ProviderStatus.Error, $"Project '{ownerName}' not found in organization '{AccountId}'");

	internal async Task MakeAzureDevOpsRequestAsync(string name, Func<Task> action)
	{
		await RequestSemaphore.WaitAsync().ConfigureAwait(false);
		try
		{
			TimeSpan waitTime = GetRateLimitWaitTime();
			if (waitTime > BaseRequestDelay)
			{
				Log.Debug($"{Name}: Rate limit pacing - waiting {waitTime.TotalMilliseconds:F0}ms before request '{name}'");
			}
			await Task.Delay(waitTime).ConfigureAwait(false);

			try
			{
				// Clear only when the action reported no status of its own. A project that matched no
				// owner used to be reported and then cleared straight away (ktsu-dev/BuildMonitor#304).
				int statusSetCountBefore = StatusSetCount;
				await BuildMonitor.MakeRequestAsync(name, action).ConfigureAwait(false);
				if (StatusSetCount == statusSetCountBefore)
				{
					ClearStatus();
				}
			}
			catch (VssServiceResponseException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.Unauthorized)
			{
				Log.Error($"{Name}: 401 Unauthorized for request '{name}' - {ex.Message}");
				OnAuthenticationFailure();
			}
			catch (VssUnauthorizedException ex)
			{
				Log.Error($"{Name}: Unauthorized for request '{name}' - {ex.Message}");
				OnAuthenticationFailure();
			}
			catch (VssServiceResponseException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.TooManyRequests)
			{
				Log.Warning($"{Name}: 429 Too Many Requests for '{name}' - {ex.Message}");
				OnRateLimitExceeded();
			}
			catch (VssServiceException ex)
			{
				Log.Error($"{Name}: VssServiceException for request '{name}' - {ex.Message}");
				SetStatus(ProviderStatus.Error, $"{Strings.ConnectionErrorMessage} {ex.Message}");
			}
			catch (HttpRequestException ex)
			{
				Log.Error($"{Name}: HttpRequestException for request '{name}' - {ex.Message}");
				SetStatus(ProviderStatus.Error, $"{Strings.ConnectionErrorMessage} {ex.Message}");
			}
		}
		finally
		{
			RequestSemaphore.Release();
		}
	}
}
