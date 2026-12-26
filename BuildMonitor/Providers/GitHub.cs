// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor;

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

using ktsu.Semantics.Strings;
using Octokit;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Provider class requires many type dependencies for GitHub API integration")]
internal sealed partial class GitHub : BuildProvider
{
	internal static BuildProviderName BuildProviderName => nameof(GitHub).As<BuildProviderName>();
	internal override BuildProviderName Name => BuildProviderName;

	/// <summary>
	/// Cache of GitHubClient instances per token to avoid race conditions
	/// when multiple concurrent requests use different tokens.
	/// </summary>
	private System.Collections.Concurrent.ConcurrentDictionary<string, GitHubClient> TokenClients { get; } = new();

	/// <summary>
	/// The currently active GitHubClient for the current async context.
	/// Set by SetCurrentClient before each API operation.
	/// Uses AsyncLocal to properly flow through async/await calls.
	/// </summary>
	private AsyncLocal<GitHubClient?> CurrentClientLocal { get; } = new();

	private GitHubClient? CurrentClient
	{
		get => CurrentClientLocal.Value;
		set => CurrentClientLocal.Value = value;
	}

	private IRepositoriesClient GitHubRepository => CurrentClient!.Repository;
	private IActionsClient GitHubActions => CurrentClient!.Actions;
	private IActionsWorkflowsClient GitHubWorkflows => GitHubActions.Workflows;
	private IActionsWorkflowRunsClient GitHubRuns => GitHubWorkflows.Runs;
	private IActionsWorkflowJobsClient GitHubJobs => GitHubWorkflows.Jobs;
	private bool ShouldDiscoverOwners { get; set; }

	/// <summary>
	/// Gets or creates a GitHubClient for the specified owner's token.
	/// Each unique token gets its own client instance to avoid race conditions.
	/// </summary>
	/// <param name="owner">Optional owner to check for specific token.</param>
	/// <returns>A GitHubClient configured with the appropriate credentials.</returns>
	private GitHubClient GetClientForOwner(Owner? owner = null)
	{
		string tokenToUse = owner?.HasToken == true ? owner.Token : Token;

		if (string.IsNullOrEmpty(tokenToUse))
		{
			// Return a client without credentials if no token
			return TokenClients.GetOrAdd(string.Empty, _ =>
				new GitHubClient(new ProductHeaderValue(Strings.FullyQualifiedApplicationName)));
		}

		return TokenClients.GetOrAdd(tokenToUse, token =>
		{
			GitHubClient client = new(new ProductHeaderValue(Strings.FullyQualifiedApplicationName))
			{
				// Token authentication (PAT) - does not require a username/AccountId.
				Credentials = new Credentials(token)
			};
			return client;
		});
	}

	/// <summary>
	/// Sets the current client for this async context.
	/// Must be called before any API operations.
	/// </summary>
	private void SetCurrentClient(Owner? owner = null) => CurrentClient = GetClientForOwner(owner);

	/// <summary>
	/// Checks if we have valid credentials for the specified owner.
	/// </summary>
	/// <param name="owner">Optional owner to check for specific token.</param>
	/// <returns>True if valid credentials are available.</returns>
	private bool HasValidCredentials(Owner? owner = null)
	{
		// A token alone is sufficient for GitHub API authentication (token auth does not
		// require a username/AccountId). Owners can be authenticated purely via their own
		// per-owner token, without the provider-level AccountId being set.
		string tokenToUse = owner?.HasToken == true ? owner.Token : Token;
		return !string.IsNullOrEmpty(tokenToUse);
	}

	private Owner? OwnerPendingTokenPopup { get; set; }

	internal override void ShowMenu()
	{
		if (Hexa.NET.ImGui.ImGui.BeginMenu(Name))
		{
			if (Hexa.NET.ImGui.ImGui.MenuItem(Strings.SetCredentials))
			{
				TriggerCredentialsPopup();
			}

			if (Hexa.NET.ImGui.ImGui.MenuItem(Strings.DiscoverAllOwners))
			{
				ShouldDiscoverOwners = true;
			}

			if (Hexa.NET.ImGui.ImGui.MenuItem(Strings.AddOwner))
			{
				TriggerAddOwnerPopup();
			}

			// Owner token submenu
			if (!Owners.IsEmpty && Hexa.NET.ImGui.ImGui.BeginMenu(Strings.SetOwnerToken))
			{
				foreach ((OwnerName ownerName, Owner owner) in Owners.OrderBy(o => o.Key.ToString()))
				{
					string menuLabel = owner.HasToken
						? $"{ownerName} {Strings.OwnerHasToken}"
						: ownerName.ToString();

					if (Hexa.NET.ImGui.ImGui.MenuItem(menuLabel))
					{
						RequestOwnerTokenPopup(owner);
					}
				}

				Hexa.NET.ImGui.ImGui.Separator();
				if (Hexa.NET.ImGui.ImGui.BeginMenu(Strings.ClearOwnerToken))
				{
					foreach ((OwnerName ownerName, Owner owner) in Owners.Where(o => o.Value.HasToken).OrderBy(o => o.Key.ToString()))
					{
						if (Hexa.NET.ImGui.ImGui.MenuItem(ownerName.ToString()))
						{
							_ = SetOwnerToken(owner, new());
							BuildMonitor.QueueSaveAppData();
						}
					}
					Hexa.NET.ImGui.ImGui.EndMenu();
				}

				Hexa.NET.ImGui.ImGui.EndMenu();
			}

			Hexa.NET.ImGui.ImGui.EndMenu();
		}
	}

	/// <summary>
	/// The "Set Owner Token" prompt, masked for the same reason as the provider's "Set Token" prompt.
	/// Its title names the owner, so it never shares a window with that prompt.
	/// </summary>
	private ImGuiCredentialPopups.TokenPopup OwnerTokenPopup { get; } = new();

	/// <summary>
	/// Opens the "Set Owner Token" prompt for <paramref name="owner"/> on the next tick, as its entry
	/// in the "Set Owner Token" menu does.
	/// </summary>
	/// <param name="owner">The owner whose token to ask for.</param>
	internal void RequestOwnerTokenPopup(Owner owner) => OwnerPendingTokenPopup = owner;

	internal override void Tick()
	{
		base.Tick();

		if (ShouldDiscoverOwners)
		{
			ShouldDiscoverOwners = false;
			_ = DiscoverOwnersAsync().ContinueWith(t =>
			{
				if (t.IsFaulted)
				{
					Log.Error($"GitHub: Owner discovery failed: {t.Exception?.InnerException?.Message ?? t.Exception?.Message}");
				}
			}, TaskScheduler.Default);
		}

		// Handle owner token popup
		if (OwnerPendingTokenPopup is not null)
		{
			Owner owner = OwnerPendingTokenPopup;
			OwnerPendingTokenPopup = null;
			OwnerTokenPopup.Open($"{Strings.SetOwnerToken}: {owner.Name}", Strings.Token, (credential) =>
			{
				_ = SetOwnerToken(owner, ToToken(credential));
				BuildMonitor.QueueSaveAppData();
			});
		}

		_ = OwnerTokenPopup.ShowIfOpen();
	}

	internal async Task DiscoverOwnersAsync()
	{
		if (!HasValidCredentials())
		{
			return;
		}

		Log.Info($"GitHub: Discovering owners for account {AccountId}");

		await MakeGitHubRequestAsync($"{Name}/discover", async () =>
		{
			// Add the authenticated user as an owner
			User currentUser = await CurrentClient!.User.Current().ConfigureAwait(false);
			OwnerName userName = currentUser.Login.As<OwnerName>();
			if (Owners.TryAdd(userName, CreateOwner(userName)))
			{
				Log.Info($"GitHub: Discovered user owner: {userName}");
				BuildMonitor.QueueSaveAppData();
			}

			// Add all organizations the user belongs to
			IReadOnlyList<Organization> organizations = await CurrentClient!.Organization.GetAllForCurrent().ConfigureAwait(false);
			foreach (Organization org in organizations)
			{
				OwnerName orgName = org.Login.As<OwnerName>();
				if (Owners.TryAdd(orgName, CreateOwner(orgName)))
				{
					Log.Info($"GitHub: Discovered organization owner: {orgName}");
					BuildMonitor.QueueSaveAppData();
				}
			}

			Log.Info($"GitHub: Owner discovery complete. Found {Owners.Count} owners");
		}).ConfigureAwait(false);
	}

	internal override async Task UpdateRepositoriesAsync(Owner owner)
	{
		if (!HasValidCredentials(owner))
		{
			return;
		}

		await MakeGitHubRequestAsync($"{Name}/{owner.Name}", async () =>
		{
			List<Octokit.Repository> allRepositories = [];

			// Check if this owner is the authenticated user - if so, use GetAllForCurrent to get private repos
			User? currentUser = null;
			try
			{
				currentUser = await CurrentClient!.User.Current().ConfigureAwait(false);
			}
			catch (AuthorizationException)
			{
				// Not authenticated, can't get current user
			}

			if (currentUser != null && currentUser.Login.Equals(owner.Name.ToString(), StringComparison.OrdinalIgnoreCase))
			{
				// This is the authenticated user - get all repos including private ones
				// Filter to only repos owned by this user (GetAllForCurrent returns repos from all orgs the user has access to)
				IReadOnlyList<Octokit.Repository> currentUserRepos = await GitHubRepository.GetAllForCurrent().ConfigureAwait(false);
				int totalCount = currentUserRepos.Count;
				foreach (Octokit.Repository repo in currentUserRepos)
				{
					if (repo.Owner.Login.Equals(owner.Name.ToString(), StringComparison.OrdinalIgnoreCase))
					{
						allRepositories.Add(repo);
					}
				}
				Log.Info($"GitHub: Found {allRepositories.Count} repositories owned by authenticated user {owner.Name} (filtered from {totalCount} accessible repos)");
			}
			else
			{
				// Try to get repositories for user - this works for both users and orgs but only public repos
				IReadOnlyList<Octokit.Repository> userRepositories;
				try
				{
					userRepositories = await GitHubRepository.GetAllForUser(owner.Name).ConfigureAwait(false);
					allRepositories.AddRange(userRepositories);
				}
				catch (NotFoundException)
				{
					// Owner might be an org-only account, try org repos instead
					userRepositories = [];
				}

				// Try to get organization repositories - this only works for orgs
				IReadOnlyList<Octokit.Repository> organizationRepositories;
				try
				{
					organizationRepositories = await GitHubRepository.GetAllForOrg(owner.Name).ConfigureAwait(false);
					allRepositories.AddRange(organizationRepositories);
				}
				catch (NotFoundException)
				{
					// Owner is not an organization, that's fine
					organizationRepositories = [];
				}
			}

			int newRepos = 0;
			int updatedRepos = 0;
			int archivedRepos = 0;
			foreach (Octokit.Repository? gitHubRepository in allRepositories)
			{
				RepositoryId repositoryId = gitHubRepository.Id.ToString(CultureInfo.InvariantCulture).As<RepositoryId>();

				if (gitHubRepository.Archived)
				{
					if (owner.Repositories.TryRemove(repositoryId, out _))
					{
						archivedRepos++;
						BuildMonitor.QueueSaveAppData();
					}
					continue;
				}

				RepositoryName repositoryName = gitHubRepository.Name.As<RepositoryName>();

				// Get existing repository or create new one
				bool isNew = false;
				Repository repository = owner.Repositories.GetOrAdd(repositoryId, _ =>
				{
					isNew = true;
					return owner.CreateRepository(repositoryName, repositoryId);
				});

				if (isNew)
				{
					newRepos++;
					Log.Info($"GitHub: Discovered repository: {owner.Name}/{repositoryName}");
				}

				// Always update properties in case they changed, the name included: the repository is
				// found by id, so a rename lands on the existing entry
				bool hasChanges = repository.UpdateProperties(repositoryName, gitHubRepository.Private, gitHubRepository.Archived, gitHubRepository.Fork);

				if (hasChanges)
				{
					updatedRepos++;
				}

				if (isNew || hasChanges)
				{
					BuildMonitor.QueueSaveAppData();
				}
			}

			if (newRepos > 0 || updatedRepos > 0 || archivedRepos > 0)
			{
				Log.Info($"GitHub: Repository update for {owner.Name}: {newRepos} new, {updatedRepos} updated, {archivedRepos} archived removed, {owner.Repositories.Count} total");
			}
		}, owner).ConfigureAwait(false);
	}

	internal override async Task UpdateBuildsAsync(Repository repository)
	{
		if (!HasValidCredentials(repository.Owner))
		{
			return;
		}

		try
		{
			await MakeGitHubRequestAsync($"{Name}/{repository.Owner.Name}/{repository.Name}", async () =>
			{
				List<Workflow> workflows = await ListAllWorkflowsAsync(GitHubWorkflows, repository.Owner.Name, repository.Name).ConfigureAwait(false);
				foreach (Workflow? workflow in workflows)
				{
					BuildName buildName = workflow.Name.As<BuildName>();
					BuildId buildId = workflow.Id.ToString(CultureInfo.InvariantCulture).As<BuildId>();

					// Get existing build or create new one
					bool isNew = false;
					Build build = repository.Builds.GetOrAdd(buildId, _ =>
					{
						isNew = true;
						return repository.CreateBuild(buildName, buildId);
					});

					// Update name if it changed (e.g., workflow file renamed)
					bool hasChanges = false;
					if (build.Name != buildName)
					{
						build.Name = buildName;
						hasChanges = true;
					}

					if (isNew || hasChanges)
					{
						BuildMonitor.QueueSaveAppData();
					}
				}
			}, repository.Owner).ConfigureAwait(false);
		}
		catch (NotFoundException)
		{
			// Repository no longer exists (deleted or inaccessible)
			if (repository.Owner.Repositories.TryRemove(repository.Id, out _))
			{
				Log.Warning($"GitHub: Repository not found, removed: {repository.Owner.Name}/{repository.Name}");
			}
		}
	}

	internal override async Task UpdateBuildAsync(Build build)
	{
		if (!HasValidCredentials(build.Owner))
		{
			Log.Warning($"GitHub: Skipping UpdateBuild {build.Owner.Name}/{build.Repository.Name}/{build.Name} - AccountId empty: {AccountId.IsEmpty()}, Owner HasToken: {build.Owner?.HasToken}, Provider Token empty: {Token.IsEmpty()}");
			return;
		}

		try
		{
			await MakeGitHubRequestAsync($"{Name}/{build.Owner.Name}/{build.Repository.Name}/{build.Name}", async () =>
		{
			WorkflowRunsResponse gitHubRuns = await GitHubRuns.ListByWorkflow(build.Owner.Name, build.Repository.Name, long.Parse(build.Id, CultureInfo.InvariantCulture), new(), new()
			{
				PageCount = 1,
				StartPage = 1,
				PageSize = 10,
			}).ConfigureAwait(false);
			Log.Debug($"GitHub: UpdateBuild {build.Owner.Name}/{build.Repository.Name}/{build.Name} - API returned {gitHubRuns.TotalCount} total, {gitHubRuns.WorkflowRuns.Count} in page");
			foreach (WorkflowRun? gitHubRun in gitHubRuns.WorkflowRuns)
			{
				await UpdateBuildRunAsync(build, gitHubRun).ConfigureAwait(false);
			}
		}, build.Owner).ConfigureAwait(false);
		}
		catch (NotFoundException)
		{
			// Build/workflow no longer exists (deleted)
			if (build.Repository.Builds.TryRemove(build.Id, out _))
			{
				Log.Warning($"GitHub: Build not found, removed: {build.Owner.Name}/{build.Repository.Name}/{build.Name}");
			}
		}
	}

	internal override async Task UpdateRunAsync(Run run)
	{
		if (!HasValidCredentials(run.Owner))
		{
			return;
		}

		try
		{
			await MakeGitHubRequestAsync($"{Name}/{run.Owner.Name}/{run.Repository.Name}/{run.Build.Name}/{run.Name}", async () =>
			{
				WorkflowRun gitHubRun = await GitHubRuns.Get(run.Owner.Name, run.Repository.Name, long.Parse(run.Id, CultureInfo.InvariantCulture)).ConfigureAwait(false);
				await UpdateRunFromWorkflowAsync(run, gitHubRun).ConfigureAwait(false);
			}, run.Owner).ConfigureAwait(false);
		}
		catch (NotFoundException)
		{
			// Run no longer exists (deleted or expired)
			if (run.Build.RemoveRun(run.Id))
			{
				Log.Warning($"GitHub: Run not found, removed: {run.Owner.Name}/{run.Repository.Name}/{run.Build.Name}/{run.Name}");
			}
		}
	}

	/// <summary>
	/// Updates the build's run for one entry of its workflow's run listing. A run the build has not seen
	/// yet is filled in before it is stored, so a run that cannot be read never leaves a half-made
	/// Pending run behind in <see cref="Build.Runs"/>, which would keep the build at High priority and
	/// show a row that never completes (ktsu-dev/BuildMonitor#400).
	/// </summary>
	internal async Task UpdateBuildRunAsync(Build build, WorkflowRun gitHubRun)
	{
		RunId runId = gitHubRun.Id.ToString(CultureInfo.InvariantCulture).As<RunId>();
		if (build.Runs.TryGetValue(runId, out Run? run))
		{
			await UpdateRunFromWorkflowAsync(run, gitHubRun).ConfigureAwait(false);
			return;
		}

		Run newRun = build.CreateRun(RunNameOf(gitHubRun, build), runId);
		await UpdateRunFromWorkflowAsync(newRun, gitHubRun).ConfigureAwait(false);
		build.Runs.TryAdd(runId, newRun);
	}

	/// <summary>
	/// The name of a workflow run, which GitHub can send as null; the run then takes its workflow's name.
	/// </summary>
	internal static RunName RunNameOf(WorkflowRun gitHubRun, Build build) =>
		(gitHubRun.Name ?? build.Name.ToString()).As<RunName>();

	/// <summary>
	/// The branch of a workflow run. GitHub sends a null head branch for a run whose head repository is
	/// gone, such as a pull request from a deleted fork, and the run then has no branch.
	/// </summary>
	internal static BranchName BranchOf(WorkflowRun gitHubRun) =>
		(gitHubRun.HeadBranch ?? string.Empty).As<BranchName>();

	private static RunStatus MapWorkflowRunStatus(WorkflowRun gitHubRun) =>
		MapWorkflowRunStatus(gitHubRun.Status, gitHubRun.Conclusion);

	/// <summary>
	/// Unknown status and conclusion pairs that have already been logged. A run in an unknown state is
	/// still ongoing and is polled every 10-60 s, so warning on every poll would push the genuine
	/// warnings out of the 1000-entry log (ktsu-dev/BuildMonitor#306).
	/// </summary>
	private static System.Collections.Concurrent.ConcurrentDictionary<string, byte> LoggedUnhandledWorkflowStatuses { get; } = new();

	internal static RunStatus MapWorkflowRunStatus(StringEnum<WorkflowRunStatus> runStatus, StringEnum<WorkflowRunConclusion>? conclusion)
	{
		RunStatus? status = conclusion switch
		{
			_ when runStatus == WorkflowRunStatus.Requested => RunStatus.Pending,
			_ when runStatus == WorkflowRunStatus.Queued => RunStatus.Pending,
			// Waiting is a job held for deployment environment approval, which can take hours
			_ when runStatus == WorkflowRunStatus.Waiting => RunStatus.Pending,
			_ when runStatus == WorkflowRunStatus.Pending => RunStatus.Pending,
			_ when runStatus == WorkflowRunStatus.InProgress => RunStatus.Running,
			_ when runStatus == WorkflowRunStatus.Completed && conclusion == WorkflowRunConclusion.Neutral => RunStatus.Success,
			_ when runStatus == WorkflowRunStatus.Completed && conclusion == WorkflowRunConclusion.Success => RunStatus.Success,
			_ when runStatus == WorkflowRunStatus.Completed && conclusion == WorkflowRunConclusion.Failure => RunStatus.Failure,
			_ when runStatus == WorkflowRunStatus.Completed && conclusion == WorkflowRunConclusion.Cancelled => RunStatus.Canceled,
			_ when runStatus == WorkflowRunStatus.Completed && conclusion == WorkflowRunConclusion.Skipped => RunStatus.Canceled,
			_ when runStatus == WorkflowRunStatus.Completed && conclusion == WorkflowRunConclusion.StartupFailure => RunStatus.Failure,
			_ when runStatus == WorkflowRunStatus.Completed && conclusion == WorkflowRunConclusion.TimedOut => RunStatus.Failure,
			// A run waiting for a maintainer to approve it (a first-time contributor's fork PR) has not run
			// anything, so nothing has failed. It is shown in the neutral state rather than as a failure, and
			// not as Pending, which would poll it every 10 s for as long as approval takes
			// (ktsu-dev/BuildMonitor#405, #332).
			_ when runStatus == WorkflowRunStatus.Completed && conclusion == WorkflowRunConclusion.ActionRequired => RunStatus.Canceled,
			_ when runStatus == WorkflowRunStatus.Completed && conclusion == WorkflowRunConclusion.Stale => RunStatus.Failure,
			_ => null,
		};

		if (status is RunStatus mapped)
		{
			return mapped;
		}

		if (LoggedUnhandledWorkflowStatuses.TryAdd($"{runStatus}/{conclusion}", 0))
		{
			Log.Warning($"GitHub: Unhandled workflow status: {runStatus}, conclusion: {conclusion} - treating as Pending");
		}

		return RunStatus.Pending;
	}

	private async Task UpdateRunFromWorkflowAsync(Run run, WorkflowRun gitHubRun)
	{
		StartAttempt(run, gitHubRun.RunStartedAt);
		run.LastUpdated = gitHubRun.UpdatedAt;
		run.Branch = BranchOf(gitHubRun);

		RunStatus previousStatus = run.Status;
		run.Status = MapWorkflowRunStatus(gitHubRun);

		// Log status transitions
		if (previousStatus != run.Status)
		{
			if (run.Status == RunStatus.Failure)
			{
				Log.Warning($"Build failed: {run.Owner.Name}/{run.Repository.Name}/{run.Build.Name} on {run.Branch}");
			}
			else if (run.Status == RunStatus.Success && previousStatus == RunStatus.Running)
			{
				Log.Info($"Build succeeded: {run.Owner.Name}/{run.Repository.Name}/{run.Build.Name} on {run.Branch}");
			}
			else if (run.Status == RunStatus.Running && previousStatus != RunStatus.Running)
			{
				Log.Info($"Build started: {run.Owner.Name}/{run.Repository.Name}/{run.Build.Name} on {run.Branch}");
			}
		}

		// Fetch error details if the run just failed or is a failure without errors
		if (ShouldFetchRunErrors(run.Status, previousStatus, run.Errors))
		{
			await FetchRunErrorsAsync(GitHubJobs, run, gitHubRun.Conclusion).ConfigureAwait(false);
		}

		// Clear errors if the run is no longer a failure
		if (run.Status != RunStatus.Failure && run.Errors.Count > 0)
		{
			run.Errors = [];
		}

		run.Build.UpdateFromRun(run);
		BuildMonitor.QueueSaveAppData();
	}

	/// <summary>
	/// Whether a run's jobs should be fetched for error details: when it has just failed, or is a
	/// failure whose errors have not been fetched yet. A completed fetch always leaves at least one
	/// error behind (see <see cref="WithRunLevelFallback"/>), so it is not repeated on every update
	/// (ktsu-dev/BuildMonitor#311). A new attempt of a failed run has its errors dropped by
	/// <see cref="StartAttempt"/>, so it is fetched again too (ktsu-dev/BuildMonitor#394).
	/// </summary>
	internal static bool ShouldFetchRunErrors(RunStatus status, RunStatus previousStatus, IReadOnlyList<string> errors) =>
		status == RunStatus.Failure && (previousStatus != RunStatus.Failure || errors.Count == 0);

	/// <summary>
	/// Whether a run read from GitHub is a later attempt than the one stored: a re-run keeps the run
	/// id and gets a new start time. A run that has never been read has no stored start time, and is
	/// not a re-run.
	/// </summary>
	internal static bool IsNewAttempt(DateTimeOffset storedStarted, DateTimeOffset started) =>
		storedStarted != default && started != storedStarted;

	/// <summary>
	/// Records the start time GitHub reports for a run. A re-run keeps the run id but starts a new
	/// attempt with its own start time, and the previous attempt's errors no longer describe the run,
	/// so they are dropped, which makes <see cref="ShouldFetchRunErrors"/> fetch them afresh if the new
	/// attempt failed too (ktsu-dev/BuildMonitor#394).
	/// </summary>
	internal static void StartAttempt(Run run, DateTimeOffset started)
	{
		if (IsNewAttempt(run.Started, started))
		{
			run.Errors = [];
		}

		run.Started = started;
	}

	/// <summary>
	/// Whether a job's conclusion is one that fails its run. A job that hit its timeout ends as
	/// <c>timed_out</c>, not <c>failure</c>, and is just as much the reason the run failed.
	/// </summary>
	internal static bool IsFailedJob(StringEnum<WorkflowJobConclusion>? conclusion) =>
		conclusion == WorkflowJobConclusion.Failure || conclusion == WorkflowJobConclusion.TimedOut;

	/// <summary>
	/// The error shown for a failed job when neither its log nor its steps name anything.
	/// </summary>
	internal static string DescribeFailedJob(string jobName, StringEnum<WorkflowJobConclusion>? conclusion) =>
		conclusion == WorkflowJobConclusion.TimedOut ? $"[{jobName}] Timed out" : $"[{jobName}] Failed";

	/// <summary>
	/// Returns the job-level errors, or a run-level message when there are none. A run that fails at
	/// startup has no jobs at all, and a failed run's jobs can all have ended as cancelled, so without
	/// this the run would show no reason for failing and its jobs would be fetched again on every update.
	/// </summary>
	internal static IReadOnlyList<string> WithRunLevelFallback(IReadOnlyList<string> errors, StringEnum<WorkflowRunConclusion>? conclusion) =>
		errors.Count > 0 ? errors : [$"Workflow failed: {conclusion?.StringValue ?? "unknown"}"];

	/// <summary>
	/// Whether an API failure is a rate limit, which must reach <see cref="MakeGitHubRequestAsync"/> so
	/// that its backoff applies, rather than being swallowed with the rest of the failures of a
	/// best-effort error fetch.
	/// </summary>
	internal static bool IsRateLimitException(ApiException exception) =>
		exception is RateLimitExceededException or SecondaryRateLimitExceededException
		|| exception.StatusCode == System.Net.HttpStatusCode.TooManyRequests
		|| (exception.StatusCode == System.Net.HttpStatusCode.Forbidden && IsRateLimitResponse(exception));

	/// <summary>
	/// The page size list calls ask for. GitHub's default is 30, the most it serves is 100.
	/// </summary>
	internal const int ListPageSize = 100;

	/// <summary>
	/// Reads every page of a GitHub list, which serves only one page per request: the jobs and
	/// workflows calls do not follow <c>Link: rel="next"</c> themselves, so a matrix's 31st job and a
	/// repository's 31st workflow were never read (ktsu-dev/BuildMonitor#414).
	/// </summary>
	/// <param name="readPage">Reads one page, returning the list's total count and that page's items.</param>
	internal static async Task<List<T>> ReadAllPagesAsync<T>(Func<ApiOptions, Task<(int TotalCount, IReadOnlyList<T> Items)>> readPage)
	{
		List<T> items = [];
		int page = 1;
		bool morePages = true;
		while (morePages)
		{
			(int totalCount, IReadOnlyList<T> pageItems) = await readPage(new ApiOptions
			{
				PageCount = 1,
				StartPage = page,
				PageSize = ListPageSize,
			}).ConfigureAwait(false);

			items.AddRange(pageItems);
			morePages = pageItems.Count > 0 && items.Count < totalCount;
			page++;
		}

		return items;
	}

	/// <summary>
	/// Reads every job of a run's latest attempt.
	/// </summary>
	internal static Task<List<WorkflowJob>> ListAllJobsAsync(IActionsWorkflowJobsClient jobsClient, string owner, string repo, long runId) =>
		ReadAllPagesAsync<WorkflowJob>(async options =>
		{
			WorkflowJobsResponse response = await jobsClient.List(owner, repo, runId, new WorkflowRunJobsRequest { Filter = WorkflowRunJobsFilter.Latest }, options).ConfigureAwait(false);
			return (response.TotalCount, response.Jobs);
		});

	/// <summary>
	/// Reads every workflow of a repository.
	/// </summary>
	internal static Task<List<Workflow>> ListAllWorkflowsAsync(IActionsWorkflowsClient workflowsClient, string owner, string repo) =>
		ReadAllPagesAsync<Workflow>(async options =>
		{
			WorkflowsResponse response = await workflowsClient.List(owner, repo, options).ConfigureAwait(false);
			return (response.TotalCount, response.Workflows);
		});

	/// <summary>
	/// Reads a failed run's jobs, and their logs, for the errors to show against it. The jobs client
	/// is passed in so the whole fetch can be driven from a test.
	/// </summary>
	internal static async Task FetchRunErrorsAsync(IActionsWorkflowJobsClient jobsClient, Run run, StringEnum<WorkflowRunConclusion>? conclusion)
	{
		try
		{
			List<WorkflowJob> jobs = await ListAllJobsAsync(jobsClient, run.Owner.Name, run.Repository.Name, long.Parse(run.Id, CultureInfo.InvariantCulture)).ConfigureAwait(false);

			List<string> errors = [];
			foreach (WorkflowJob? job in jobs)
			{
				if (IsFailedJob(job.Conclusion))
				{
					// Try to fetch and parse the job logs for actual error messages
					List<string> logErrors = await FetchJobLogErrorsAsync(jobsClient, run.Owner.Name, run.Repository.Name, job.Id).ConfigureAwait(false);

					if (logErrors.Count > 0)
					{
						foreach (string logError in logErrors)
						{
							errors.Add($"[{job.Name}] {logError}");
						}
					}
					else
					{
						// Fall back to failed step names if no log errors found
						List<WorkflowJobStep> failedSteps = [.. job.Steps.Where(s => s.Conclusion == WorkflowJobConclusion.Failure)];
						if (failedSteps.Count > 0)
						{
							foreach (WorkflowJobStep step in failedSteps)
							{
								errors.Add($"[{job.Name}] {step.Name}");
							}
						}
						else
						{
							errors.Add(DescribeFailedJob(job.Name, job.Conclusion));
						}
					}
				}
			}

			run.Errors = WithRunLevelFallback(errors, conclusion);
		}
		catch (NotFoundException)
		{
			// The run's jobs are gone, so a later fetch will not find them either
			run.Errors = WithRunLevelFallback([], conclusion);
		}
		catch (ApiException e) when (!IsRateLimitException(e))
		{
			// API error, ignore: the errors stay empty, so the next update tries again
		}
	}

	private static async Task<List<string>> FetchJobLogErrorsAsync(IActionsWorkflowJobsClient jobsClient, string owner, string repo, long jobId)
	{
		List<string> errors = [];
		try
		{
			string logs = await jobsClient.GetLogs(owner, repo, jobId).ConfigureAwait(false);
			errors = ParseLogForErrors(logs);
		}
		catch (NotFoundException)
		{
			// Logs not found, ignore
		}
		catch (ApiException e) when (!IsRateLimitException(e))
		{
			// API error, ignore
		}
		return errors;
	}

	[GeneratedRegex(@"(?:^|\s)error\s*:", RegexOptions.IgnoreCase)]
	private static partial Regex ErrorPatternRegex();

	/// <summary>
	/// Collects the distinct error messages in a job log, at most ten of them.
	/// </summary>
	/// <param name="logs">The job log text.</param>
	/// <returns>The error messages, in the order they first appear.</returns>
	internal static List<string> ParseLogForErrors(string logs)
	{
		List<string> errors = [];
		HashSet<string> seenErrors = new(StringComparer.OrdinalIgnoreCase);

		string[] lines = logs.Split('\n');
		foreach (string line in lines)
		{
			string trimmedLine = line.Trim();

			// GitHub Actions error annotations: ##[error]message
			if (trimmedLine.Contains("##[error]", StringComparison.OrdinalIgnoreCase))
			{
				int errorIndex = trimmedLine.IndexOf("##[error]", StringComparison.OrdinalIgnoreCase);
				string errorMessage = trimmedLine[(errorIndex + 9)..].Trim();
				if (!string.IsNullOrWhiteSpace(errorMessage) && seenErrors.Add(errorMessage))
				{
					errors.Add(errorMessage);
				}
			}
			// Common error patterns: "error:" or "Error:" at start or after timestamp
			// The message starts where the regex matched, not at the first "error" in the line,
			// which may be part of a path such as src/errors.c (ktsu-dev/BuildMonitor#415)
			else if (ErrorPatternRegex().Match(trimmedLine) is { Success: true } match)
			{
				string errorMessage = trimmedLine[(match.Index + match.Length)..].Trim();
				if (!string.IsNullOrWhiteSpace(errorMessage) && seenErrors.Add(errorMessage))
				{
					errors.Add(errorMessage);
				}
			}
		}

		// Limit to first 10 errors to avoid overwhelming the UI
		return [.. errors.Take(10)];
	}

	/// <summary>
	/// Runs one GitHub API request, handling the failures this provider knows how to absorb.
	/// </summary>
	/// <param name="name">The request name, used for logging and in-flight tracking.</param>
	/// <param name="action">The API call to make.</param>
	/// <param name="owner">The owner whose token the call should use, if any.</param>
	/// <returns>
	/// <see langword="true"/> if the request completed, <see langword="false"/> if it failed in one
	/// of the ways handled here. An unhandled <see cref="ApiException"/> status still propagates.
	/// </returns>
	/// <remarks>
	/// The answer matters because the failures handled here are handled silently: the status is set
	/// and the failure is logged, but nothing is rethrown. A caller that assumed reaching the next
	/// line meant success therefore reported success for a request that never happened -- which is
	/// what the workflow actions did, telling the user a re-run or cancel had worked while the
	/// provider was rate limited or its token had just been revoked.
	/// </remarks>
	[System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0010:Add missing cases", Justification = "<Pending>")]
	internal async Task<bool> MakeGitHubRequestAsync(string name, Func<Task> action, Owner? owner = null)
	{
		await RequestSemaphore.WaitAsync().ConfigureAwait(false);
		try
		{
			// Set the current client for this request - each token gets its own
			// GitHubClient instance to avoid race conditions when multiple
			// concurrent requests use different owner tokens
			SetCurrentClient(owner);

			// Which credential this request is sent with decides which one a rejection condemns.
			Owner? tokenOwner = owner?.HasToken == true ? owner : null;

			// Use smart waiting: if rate limited with a known reset time, wait until reset
			TimeSpan waitTime = GetRateLimitWaitTime();
			if (waitTime > BaseRequestDelay)
			{
				Log.Debug($"{Name}: Rate limit pacing - waiting {waitTime.TotalMilliseconds:F0}ms before request '{name}'");
			}
			await Task.Delay(waitTime).ConfigureAwait(false);

			try
			{
				await BuildMonitor.MakeRequestAsync(name, action).ConfigureAwait(false);

				// Update rate limit budget from successful response for pre-emptive pacing
				UpdateRateLimitFromApiInfo();

				ClearStatus();
				return true;
			}
			catch (AuthorizationException)
			{
				Log.Error($"{Name}: AuthorizationException for request '{name}'");
				if (tokenOwner is not null)
				{
					OnOwnerAuthenticationFailure(tokenOwner);
				}
				else
				{
					OnAuthenticationFailure();
				}

				return false;
			}
			catch (ApiException e)
			{
				switch (e.HttpResponse?.StatusCode)
				{
					case System.Net.HttpStatusCode.Forbidden:
						// GitHub returns 403 for both auth failures and rate limits
						// Check if this is a rate limit response before clearing credentials
						if (IsRateLimitResponse(e))
						{
							Log.Warning($"{Name}: 403 Rate limited for request '{name}'");
							OnRateLimitExceeded(ParseRateLimitResetTime(e));
						}
						else
						{
							// A token that is not allowed to make this one request -- a workflow
							// dispatch without actions: write, say -- is still a working token.
							// The refusal belongs to this request, not to the credentials.
							Log.Error($"{Name}: 403 Forbidden for request '{name}' - {e.Message}");
							SetStatus(ProviderStatus.Error, $"{Strings.Forbidden}: {name}");
						}
						break;
					case System.Net.HttpStatusCode.TooManyRequests:
						Log.Warning($"{Name}: 429 Too Many Requests for '{name}'");
						OnRateLimitExceeded(ParseRateLimitResetTime(e));
						break;
					default:
						Log.Error($"{Name}: ApiException ({e.HttpResponse?.StatusCode}) for request '{name}' - {e.Message}");
						throw;
				}

				return false;
			}
			catch (HttpRequestException ex)
			{
				Log.Error($"{Name}: Connection error - {ex.Message}");
				SetStatus(ProviderStatus.Error, $"{Strings.ConnectionErrorMessage} {ex.Message}");
				return false;
			}
		}
		finally
		{
			RequestSemaphore.Release();
		}
	}

	/// <summary>
	/// Clears an owner's override token after GitHub rejected it.
	/// </summary>
	/// <param name="owner">The owner whose token the rejected request was sent with.</param>
	/// <remarks>
	/// The provider credentials were not used for the request, so they are left alone: clearing them
	/// took every other owner offline while the token that actually failed stayed in place and kept
	/// being sent, and rejected, every cycle. Clearing the owner token instead lets that owner fall
	/// back to the provider token until a new one is set.
	/// </remarks>
	private void OnOwnerAuthenticationFailure(Owner owner)
	{
		Log.Error($"{Name}: Authentication failed for owner '{owner.Name}' - owner token cleared");
		_ = owner.TrySetToken(new());
		SetStatus(ProviderStatus.AuthFailed, $"{Strings.AuthFailedMessage} ({owner.Name})");
	}

	/// <summary>
	/// Updates the rate limit budget from the last API response.
	/// Uses Octokit's GetLastApiInfo() to retrieve rate limit headers.
	/// </summary>
	private void UpdateRateLimitFromApiInfo() => UpdateRateLimitFromApiInfo(CurrentClient?.GetLastApiInfo());

	/// <summary>
	/// Updates the rate limit budget from an API response's rate limit, unless the response carried
	/// none. A job-log download ends on a redirect to blob storage, which sends no
	/// <c>X-RateLimit-*</c> headers, and Octokit then reports a limit of 0 rather than no limit.
	/// Recording that read the budget as 0/0, which <see cref="BuildProvider.BudgetPercentage"/> treats
	/// as unknown, so the low-budget limits switched off (ktsu-dev/BuildMonitor#401).
	/// </summary>
	/// <param name="apiInfo">The API information from the last response, if any.</param>
	internal void UpdateRateLimitFromApiInfo(ApiInfo? apiInfo)
	{
		if (apiInfo?.RateLimit is { Limit: > 0 } rateLimit)
		{
			UpdateRateLimitBudget(
				rateLimit.Remaining,
				rateLimit.Limit,
				rateLimit.Reset);
		}
	}

	private static DateTimeOffset? ParseRateLimitResetTime(ApiException exception) =>
		ParseRateLimitResetTime(exception, DateTimeOffset.UtcNow);

	/// <summary>
	/// Works out when a rate-limited request may be retried, following GitHub's guidance: honour
	/// <c>Retry-After</c> when it is sent, wait for <c>X-RateLimit-Reset</c> only when the primary
	/// budget is spent, and otherwise back off for a minute.
	/// </summary>
	/// <remarks>
	/// A secondary limit can be hit with most of the hourly budget left, and its
	/// <c>X-RateLimit-Reset</c> is still the end of the primary window, often most of an hour away.
	/// Reading only that header paused polling for the 10-minute cap rather than the minute or so
	/// GitHub asked for (ktsu-dev/BuildMonitor#385).
	/// </remarks>
	/// <param name="exception">The rate-limited response.</param>
	/// <param name="now">The current time, which a relative <c>Retry-After</c> counts from.</param>
	/// <returns>When to retry, or <see langword="null"/> when the response carried no headers.</returns>
	internal static DateTimeOffset? ParseRateLimitResetTime(ApiException exception, DateTimeOffset now)
	{
		IReadOnlyDictionary<string, string>? headers = exception.HttpResponse?.Headers;
		if (headers == null)
		{
			return null;
		}

		if (TryGetHeader(headers, "Retry-After", out string? retryAfterValue))
		{
			if (int.TryParse(retryAfterValue, NumberStyles.None, CultureInfo.InvariantCulture, out int retryAfterSeconds))
			{
				return now + TimeSpan.FromSeconds(retryAfterSeconds);
			}

			if (DateTimeOffset.TryParseExact(retryAfterValue, "r", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset retryAt))
			{
				return retryAt;
			}
		}

		if (TryGetHeader(headers, "X-RateLimit-Remaining", out string? remainingValue) &&
			int.TryParse(remainingValue, CultureInfo.InvariantCulture, out int remaining) &&
			remaining == 0 &&
			TryGetHeader(headers, "X-RateLimit-Reset", out string? resetValue) &&
			long.TryParse(resetValue, CultureInfo.InvariantCulture, out long unixTimestamp))
		{
			return DateTimeOffset.FromUnixTimeSeconds(unixTimestamp);
		}

		return now + SecondaryRateLimitBackoff;
	}

	/// <summary>
	/// Looks a response header up by name, ignoring case as HTTP does.
	/// </summary>
	/// <remarks>
	/// Octokit keys <see cref="IResponse.Headers"/> case-sensitively, by each name as it arrived on
	/// the wire. GitHub sends <c>x-ratelimit-remaining</c> in lowercase, so an exact-case lookup of
	/// <c>X-RateLimit-Remaining</c> missed it and a spent budget was retried every minute
	/// (ktsu-dev/BuildMonitor#389).
	/// </remarks>
	/// <param name="headers">The response headers.</param>
	/// <param name="name">The header name, in any casing.</param>
	/// <param name="value">The header's value, when it is present.</param>
	/// <returns>Whether the header is present.</returns>
	internal static bool TryGetHeader(IReadOnlyDictionary<string, string> headers, string name, [NotNullWhen(true)] out string? value)
	{
		if (headers.TryGetValue(name, out value))
		{
			return true;
		}

		KeyValuePair<string, string> match = headers.FirstOrDefault(header => string.Equals(header.Key, name, StringComparison.OrdinalIgnoreCase));
		value = match.Value;
		return match.Key is not null;
	}

	/// <summary>
	/// How long to back off from a secondary rate limit that names no <c>Retry-After</c>. GitHub asks
	/// for at least a minute.
	/// </summary>
	internal static TimeSpan SecondaryRateLimitBackoff { get; } = TimeSpan.FromMinutes(1);

	private static bool IsRateLimitResponse(ApiException exception)
	{
		if (exception.HttpResponse?.Headers == null)
		{
			return false;
		}

		// Check if X-RateLimit-Remaining is 0, indicating rate limit exceeded
		if (TryGetHeader(exception.HttpResponse.Headers, "X-RateLimit-Remaining", out string? remainingValue) &&
			int.TryParse(remainingValue, CultureInfo.InvariantCulture, out int remaining) &&
			remaining == 0)
		{
			return true;
		}

		// Also check for "rate limit" in the error message as a fallback
		return exception.Message.Contains("rate limit", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Runs one workflow action and answers whether it actually happened.
	/// </summary>
	/// <param name="owner">The owner whose credentials the action runs under.</param>
	/// <param name="name">The request name, used for logging and in-flight tracking.</param>
	/// <param name="action">The API call to make.</param>
	/// <returns><see langword="true"/> only if the request reached GitHub and succeeded.</returns>
	/// <remarks>
	/// The three workflow actions had this guard and these catch blocks copied between them, and all
	/// three read reaching the line after the request as success. They did not: the failures this
	/// provider handles are swallowed by <see cref="MakeGitHubRequestAsync"/> without rethrowing, so
	/// the catch blocks never fired for them and the action reported a success that never happened.
	/// One copy, returning what the request returned, is what keeps that answer honest -- and taking
	/// the call as a delegate is what lets a test drive the refusal without reaching the network.
	/// </remarks>
	internal async Task<bool> RunWorkflowActionAsync(Owner owner, string name, Func<Task> action)
	{
		if (!HasValidCredentials(owner))
		{
			return false;
		}

		try
		{
			return await MakeGitHubRequestAsync(name, action, owner).ConfigureAwait(false);
		}
		catch (NotFoundException)
		{
			return false;
		}
		catch (ApiException)
		{
			return false;
		}
	}

	/// <summary>
	/// Re-runs a workflow run.
	/// </summary>
	/// <param name="run">The workflow run to re-run.</param>
	/// <returns>True if the operation was successful, false otherwise.</returns>
	internal async Task<bool> RerunWorkflowAsync(Run run) => await RunWorkflowActionAsync(run.Owner, $"{Name}/{run.Owner.Name}/{run.Repository.Name}/rerun/{run.Id}", async () => await GitHubRuns.Rerun(run.Owner.Name, run.Repository.Name, long.Parse(run.Id, CultureInfo.InvariantCulture)).ConfigureAwait(false)).ConfigureAwait(false);

	/// <summary>
	/// Cancels a running workflow.
	/// </summary>
	/// <param name="run">The workflow run to cancel.</param>
	/// <returns>True if the operation was successful, false otherwise.</returns>
	internal async Task<bool> CancelWorkflowAsync(Run run) => await RunWorkflowActionAsync(run.Owner, $"{Name}/{run.Owner.Name}/{run.Repository.Name}/cancel/{run.Id}", async () => await GitHubRuns.Cancel(run.Owner.Name, run.Repository.Name, long.Parse(run.Id, CultureInfo.InvariantCulture)).ConfigureAwait(false)).ConfigureAwait(false);

	/// <summary>
	/// Triggers a workflow dispatch event.
	/// </summary>
	/// <param name="build">The workflow build to trigger.</param>
	/// <param name="branch">The branch to run the workflow on.</param>
	/// <returns>True if the operation was successful, false otherwise.</returns>
	internal async Task<bool> TriggerWorkflowAsync(Build build, BranchName branch) => await RunWorkflowActionAsync(build.Owner, $"{Name}/{build.Owner.Name}/{build.Repository.Name}/dispatch/{build.Name}", async () => await GitHubActions.Workflows.CreateDispatch(build.Owner.Name, build.Repository.Name, long.Parse(build.Id, CultureInfo.InvariantCulture), new CreateWorkflowDispatch(branch) { Inputs = new Dictionary<string, object>() }).ConfigureAwait(false)).ConfigureAwait(false);
}
