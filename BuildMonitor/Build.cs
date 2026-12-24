// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor;

using System.Collections.Concurrent;
using ktsu.Semantics.Strings;

internal sealed record class BuildName : SemanticString<BuildName> { }
internal sealed record class BuildId : SemanticString<BuildId> { }

internal sealed class Build
{
	private readonly Lock _updateLock = new();

	public BuildName Name { get; set; } = new();
	public BuildId Id { get; set; } = new();
	public Owner Owner { get; set; } = new();
	public Repository Repository { get; set; } = new();
	public bool Enabled { get; set; }
	public ConcurrentDictionary<RunId, Run> Runs { get; init; } = [];
	public DateTimeOffset LastStarted { get; set; }
	public DateTimeOffset LastUpdated { get; set; }
	public TimeSpan LastDuration => LastUpdated - LastStarted;
	public RunStatus LastStatus { get; set; }
	internal bool IsOngoing => !Runs.IsEmpty && LastStatus is RunStatus.Pending or RunStatus.Running;

	/// <summary>
	/// Gets whether the build has left the tracked hierarchy: its repository no longer holds it, or its
	/// owner no longer holds its repository.
	/// </summary>
	/// <remarks>
	/// A provider drops an archived or missing repository from its owner and leaves the repository's own
	/// builds as they were. Checking only the repository's builds missed that, so the build kept being
	/// polled, unseen, for the rest of the session (ktsu-dev/BuildMonitor#312).
	/// </remarks>
	internal bool IsDetached => !Repository.Builds.ContainsKey(Id) || !Repository.Owner.Repositories.ContainsKey(Repository.Id);

	/// <summary>
	/// Gets a value indicating whether any of the build's runs, on any branch, is still pending or running.
	/// <see cref="IsOngoing"/> reads only the most recently started run, so an earlier run on another
	/// branch that is still going was missed once a later one finished (ktsu-dev/BuildMonitor#392).
	/// It is read from the runs alone, not from the cached <see cref="LastStatus"/>: a saved status can
	/// name a run that has since been deleted (ktsu-dev/BuildMonitor#406).
	/// </summary>
	internal bool HasOngoingRun => Runs.Values.Any(run => run.IsOngoing);

	/// <summary>
	/// Returns whether the newest run on any branch failed and was last updated after <paramref name="since"/>.
	/// </summary>
	/// <param name="since">The earliest update time that counts as recent.</param>
	/// <returns><see langword="true"/> if some branch's newest run is a recent failure.</returns>
	internal bool HasRecentBranchFailure(DateTimeOffset since)
	{
		return Runs.Values
			.GroupBy(run => run.Branch)
			.Select(branch => branch.MaxBy(run => run.Started)!)
			.Any(newest => newest.Status == RunStatus.Failure && newest.LastUpdated > since);
	}

	/// <summary>
	/// Calculates the estimated duration for this build using sophisticated statistical methods.
	/// Uses all successful runs across all branches.
	/// </summary>
	/// <returns>The estimated duration, or TimeSpan.Zero if insufficient data.</returns>
	internal TimeSpan CalculateEstimatedDuration() => DurationEstimator.EstimateDuration(this);

	/// <summary>
	/// Calculates the estimated duration for this build on a specific branch.
	/// Falls back to overall build estimation if branch has insufficient data.
	/// </summary>
	/// <param name="branch">The branch to estimate for.</param>
	/// <returns>The estimated duration, or TimeSpan.Zero if insufficient data.</returns>
	internal TimeSpan CalculateEstimatedDuration(BranchName branch) => DurationEstimator.EstimateDuration(this, branch);

	/// <summary>
	/// How many of a build's newest runs are always kept, whatever their branch or status.
	/// </summary>
	internal const int RetainedNewestRuns = 50;

	/// <summary>
	/// How long a branch keeps its newest run, and so its table row, after that run started.
	/// </summary>
	internal static readonly TimeSpan BranchRetention = TimeSpan.FromDays(30);

	/// <summary>
	/// Drops runs that nothing needs any more, so <see cref="Runs"/> and the app data file stay bounded
	/// while a busy workflow is polled for months (ktsu-dev/BuildMonitor#313).
	/// </summary>
	/// <param name="now">The current instant, which the branch retention window is measured back from.</param>
	/// <returns>The number of runs removed.</returns>
	/// <remarks>
	/// A run is kept when any of these holds:
	/// <list type="bullet">
	/// <item>it is still pending or running;</item>
	/// <item>it is one of the build's <see cref="RetainedNewestRuns"/> newest runs;</item>
	/// <item>it is one of the newest <see cref="DurationEstimator.MaxSamplesToConsider"/> successful runs,
	/// which is every sample the duration estimator reads;</item>
	/// <item>it is the newest run on a branch that ran within <see cref="BranchRetention"/>.</item>
	/// </list>
	/// A branch with any run kept also keeps its newest run, so its row always shows its latest run;
	/// a branch none of whose runs is kept disappears from the table.
	/// </remarks>
	internal int PruneRuns(DateTimeOffset now)
	{
		List<Run> runs = [.. Runs.Values];
		if (runs.Count <= RetainedNewestRuns)
		{
			return 0;
		}

		HashSet<RunId> kept = [.. runs.Where(run => run.IsOngoing).Select(run => run.Id)];
		kept.UnionWith(runs
			.OrderByDescending(run => run.Started)
			.Take(RetainedNewestRuns)
			.Select(run => run.Id));
		kept.UnionWith(runs
			.Where(run => run.Status == RunStatus.Success)
			.OrderByDescending(run => run.Started)
			.Take(DurationEstimator.MaxSamplesToConsider)
			.Select(run => run.Id));
		kept.UnionWith(runs
			.GroupBy(run => run.Branch)
			.Select(branch => branch.MaxBy(run => run.Started)!)
			.Where(newest => now - newest.Started <= BranchRetention)
			.Select(newest => newest.Id));

		// A branch is kept or dropped as a whole: when any of its runs is kept, so is its newest run, or the
		// table would show an older run as the branch's latest (ktsu-dev/BuildMonitor#418).
		HashSet<BranchName> keptBranches = [.. runs.Where(run => kept.Contains(run.Id)).Select(run => run.Branch)];
		kept.UnionWith(runs
			.Where(run => keptBranches.Contains(run.Branch))
			.GroupBy(run => run.Branch)
			.Select(branch => branch.MaxBy(run => run.Started)!.Id));

		int removed = 0;
		foreach (Run run in runs.Where(run => !kept.Contains(run.Id)))
		{
			if (Runs.TryRemove(run.Id, out _))
			{
				removed++;
			}
		}

		return removed;
	}

	internal TimeSpan CalculateETA()
	{
		TimeSpan estimate = CalculateEstimatedDuration();
		TimeSpan duration = IsOngoing ? Clock.UtcNow - LastStarted : LastDuration;
		return duration < estimate ? estimate - duration : TimeSpan.Zero;
	}

	internal Run CreateRun(RunName name) => CreateRun(name, name.As<RunId>());
	internal Run CreateRun(RunName name, RunId id)
	{
		return new()
		{
			Name = name,
			Id = id,
			Build = this,
			Repository = Repository,
			Owner = Owner,
			Enabled = true
		};
	}

	/// <summary>
	/// Removes a run, such as one the provider reports as deleted, and recomputes <see cref="LastStarted"/>,
	/// <see cref="LastUpdated"/> and <see cref="LastStatus"/> from the runs that remain. Without that, a
	/// deleted run that was still running stayed the build's newest run, because only a later run replaces
	/// it (ktsu-dev/BuildMonitor#406).
	/// </summary>
	/// <param name="id">The id of the run to remove.</param>
	/// <returns><see langword="true"/> if the run was removed.</returns>
	internal bool RemoveRun(RunId id)
	{
		lock (_updateLock)
		{
			if (!Runs.TryRemove(id, out _))
			{
				return false;
			}

			Run? newest = Runs.Values
				.OrderByDescending(run => run.Started)
				.ThenByDescending(run => run.LastUpdated)
				.FirstOrDefault();

			LastStarted = newest?.Started ?? default;
			LastUpdated = newest?.LastUpdated ?? default;
			LastStatus = newest?.Status ?? default;
			return true;
		}
	}

	internal void UpdateFromRun(Run run)
	{
		lock (_updateLock)
		{
			// Use Started time to track the most recently initiated run,
			// not LastUpdated which can change when older runs are re-fetched
			if (run.Started > LastStarted)
			{
				LastStarted = run.Started;
				LastUpdated = run.LastUpdated;
				LastStatus = run.Status;
			}
			else if (run.Started == LastStarted && (run.LastUpdated > LastUpdated || (IsOngoing && !run.IsOngoing)))
			{
				// Same run being updated with newer data. A run that has finished is always taken
				// over an ongoing one, because a provider may stamp an in-progress poll with the
				// local clock and the completion with the server's finish time, which can be earlier.
				LastUpdated = run.LastUpdated;
				LastStatus = run.Status;
			}
		}
	}
}
