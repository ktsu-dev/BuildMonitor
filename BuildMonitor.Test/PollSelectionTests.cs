// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor.Test;

using ktsu.Semantics.Strings;

using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Covers which builds and runs are polled while a column filter hides them. Polling used to skip
/// whatever the filters hid, and the Status filter reads the latest run that only polling finds, so
/// under a "failure" filter a passing build was never polled again and its next failure never
/// appeared (ktsu-dev/BuildMonitor#318).
/// </summary>
/// <remarks>
/// The filters live on the process-wide <see cref="BuildMonitor.AppData"/>, so these run outside the
/// parallel phase and put a fresh instance back afterwards.
/// </remarks>
[TestClass]
[DoNotParallelize]
public sealed class PollSelectionTests
{
	private sealed class StubProvider : BuildProvider
	{
		internal override BuildProviderName Name { get; } = "Stub".As<BuildProviderName>();

		internal override Task UpdateRepositoriesAsync(Owner owner) => Task.CompletedTask;
		internal override Task UpdateBuildsAsync(Repository repository) => Task.CompletedTask;
		internal override Task UpdateBuildAsync(Build build) => Task.CompletedTask;
		internal override Task UpdateRunAsync(Run run) => Task.CompletedTask;
	}

	[TestInitialize]
	public void SetUp() => BuildMonitor.AppData = new();

	[TestCleanup]
	public void TearDown() => BuildMonitor.AppData = new();

	private static Run AddBuildWithRun(RunStatus status)
	{
		Owner owner = new StubProvider().CreateOwner("ktsu-dev".As<OwnerName>());
		Repository repository = owner.CreateRepository("BuildMonitor".As<RepositoryName>());
		Build build = repository.CreateBuild("dotnet.yml".As<BuildName>());
		Assert.IsTrue(repository.Builds.TryAdd(build.Id, build));

		Run run = build.CreateRun("1".As<RunName>());
		run.Branch = "main".As<BranchName>();
		run.Status = status;
		build.Runs[run.Id] = run;
		return run;
	}

	private static List<KeyValuePair<BuildId, BuildSync>> DueBuild(Build build)
	{
		BuildSync sync = new() { Build = build, ElapsedOverride = () => TimeSpan.FromHours(1) };
		return [new(build.Id, sync)];
	}

	private static List<KeyValuePair<RunId, RunSync>> DueRun(Run run)
	{
		RunSync sync = new() { Run = run, ElapsedOverride = () => TimeSpan.FromHours(1) };
		return [new(run.Id, sync)];
	}

	[TestMethod]
	public void APassingBuildIsPolledUnderAFailureStatusFilter()
	{
		// Arrange
		Run run = AddBuildWithRun(RunStatus.Success);
		BuildMonitor.AppData.FilterStatus = "failure";
		Assert.IsFalse(BuildMonitor.ShouldShowBuildBranch(run.Build, run.Branch), "The filter should hide the passing build");

		// Act
		List<KeyValuePair<BuildId, BuildSync>> polled = BuildMonitor.SelectBuildsToPoll(DueBuild(run.Build));

		// Assert
		Assert.HasCount(1, polled, "A hidden build must still be polled, or its next failing run is never fetched");
	}

	[TestMethod]
	public void ABuildHiddenByAnotherColumnFilterIsStillPolled()
	{
		// Arrange
		Run run = AddBuildWithRun(RunStatus.Success);
		BuildMonitor.AppData.FilterRepository = "SomeOtherRepository";
		Assert.IsFalse(BuildMonitor.ShouldShowBuildBranch(run.Build, run.Branch), "The filter should hide the build");

		// Act
		List<KeyValuePair<BuildId, BuildSync>> polled = BuildMonitor.SelectBuildsToPoll(DueBuild(run.Build));

		// Assert
		Assert.HasCount(1, polled, "Clearing the filter should not reveal a build that stopped updating while hidden");
	}

	[TestMethod]
	public void ARunningRunHiddenByAFilterKeepsUpdating()
	{
		// Arrange
		Run run = AddBuildWithRun(RunStatus.Running);
		BuildMonitor.AppData.FilterStatus = "failure";
		Assert.IsFalse(BuildMonitor.ShouldShowBuildBranch(run.Build, run.Branch), "The filter should hide the running build");

		// Act
		List<KeyValuePair<RunId, RunSync>> polled = BuildMonitor.SelectRunsToPoll(DueRun(run));

		// Assert
		Assert.HasCount(1, polled, "Clearing the filter should not reveal a run whose status froze while hidden");
	}

	[TestMethod]
	public void ABuildNotYetDueIsNotPolled()
	{
		// Arrange
		Run run = AddBuildWithRun(RunStatus.Success);
		BuildSync sync = new() { Build = run.Build, ElapsedOverride = () => TimeSpan.Zero };

		// Act
		List<KeyValuePair<BuildId, BuildSync>> polled = BuildMonitor.SelectBuildsToPoll([new(run.Build.Id, sync)]);

		// Assert
		Assert.IsEmpty(polled, "Dropping the filter gate must not drop the interval");
	}
}
