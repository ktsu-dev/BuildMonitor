// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor.Test;

using ktsu.Semantics.Strings;

using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Covers the syncs of a repository that was archived or removed. The providers drop such a repository
/// from its owner but leave its builds in place, and a sync only checked that its build was still in its
/// repository, so it kept polling the build for the rest of the session. A repository unarchived in the
/// same session was then discovered as new objects with the same ids, and the stale sync kept the key,
/// so the build on screen never updated (ktsu-dev/BuildMonitor#312).
/// </summary>
/// <remarks>
/// These use the process-wide sync collections, so they run outside the parallel phase and clear them
/// afterwards.
/// </remarks>
[TestClass]
[DoNotParallelize]
public sealed class DetachedSyncTests
{
	private sealed class StubProvider : BuildProvider
	{
		internal override BuildProviderName Name { get; } = "Stub".As<BuildProviderName>();

		internal override Task UpdateRepositoriesAsync(Owner owner) => Task.CompletedTask;
		internal override Task UpdateBuildsAsync(Repository repository) => Task.CompletedTask;
		internal override Task UpdateBuildAsync(Build build) => Task.CompletedTask;
		internal override Task UpdateRunAsync(Run run) => Task.CompletedTask;
	}

	[TestCleanup]
	public void TearDown()
	{
		BuildMonitor.BuildSyncCollection.Clear();
		BuildMonitor.RunSyncCollection.Clear();
	}

	private static Repository Discover(Owner owner)
	{
		// What a discovery pass does: GetOrAdd the repository on its owner, then the build on the repository.
		Repository repository = owner.Repositories.GetOrAdd("1".As<RepositoryId>(), id => owner.CreateRepository("repo".As<RepositoryName>(), id));
		_ = repository.Builds.GetOrAdd("2".As<BuildId>(), id => repository.CreateBuild("dotnet.yml".As<BuildName>(), id));
		return repository;
	}

	private static Build OnlyBuild(Repository repository) => repository.Builds.Values.Single();

	private static Run AddRunningRun(Build build)
	{
		Run run = build.CreateRun("3".As<RunName>());
		run.Status = RunStatus.Running;
		build.Runs[run.Id] = run;
		return run;
	}

	[TestMethod]
	public void ABuildInATrackedRepositoryIsNotOrphaned()
	{
		Owner owner = new StubProvider().CreateOwner("ktsu-dev".As<OwnerName>());
		Build build = OnlyBuild(Discover(owner));

		Assert.IsFalse(new BuildSync { Build = build }.IsOrphaned);
		Assert.IsFalse(new RunSync { Run = AddRunningRun(build) }.IsOrphaned);
	}

	[TestMethod]
	public void ABuildWhoseRepositoryWasRemovedIsOrphaned()
	{
		// Arrange
		Owner owner = new StubProvider().CreateOwner("ktsu-dev".As<OwnerName>());
		Repository repository = Discover(owner);
		Build build = OnlyBuild(repository);
		BuildSync buildSync = new() { Build = build };
		RunSync runSync = new() { Run = AddRunningRun(build) };

		// Act: what GitHub.UpdateRepositoriesAsync does with an archived repository
		Assert.IsTrue(owner.Repositories.TryRemove(repository.Id, out _));

		// Assert
		Assert.IsTrue(buildSync.IsOrphaned, "The build left the table with its repository, so it should stop being polled");
		Assert.IsFalse(buildSync.ShouldUpdate);
		Assert.IsTrue(runSync.IsOrphaned, "A run of that build should stop being polled too");
	}

	[TestMethod]
	public void PruningDropsTheSyncsOfARemovedRepository()
	{
		// Arrange
		Owner owner = new StubProvider().CreateOwner("ktsu-dev".As<OwnerName>());
		Repository repository = Discover(owner);
		Build build = OnlyBuild(repository);
		Run run = AddRunningRun(build);
		BuildMonitor.TrackBuild(build);
		Assert.IsTrue(BuildMonitor.RunSyncCollection.TryAdd(run.Id, new() { Run = run }));
		Assert.IsTrue(owner.Repositories.TryRemove(repository.Id, out _));

		// Act
		BuildMonitor.PruneOrphanedAndCompletedSyncs();

		// Assert
		Assert.IsFalse(BuildMonitor.BuildSyncCollection.ContainsKey(build.Id));
		Assert.IsFalse(BuildMonitor.RunSyncCollection.ContainsKey(run.Id));
	}

	[TestMethod]
	public void ARediscoveredBuildGetsASyncOfItsOwn()
	{
		// Arrange: archived, its sync not yet pruned, then unarchived and discovered afresh
		Owner owner = new StubProvider().CreateOwner("ktsu-dev".As<OwnerName>());
		Build archived = OnlyBuild(Discover(owner));
		BuildMonitor.TrackBuild(archived);
		Assert.IsTrue(owner.Repositories.TryRemove(archived.Repository.Id, out _));
		Build rediscovered = OnlyBuild(Discover(owner));
		Assert.AreNotSame(archived, rediscovered, "Discovery should create new objects for the unarchived repository");
		Assert.AreEqual(archived.Id, rediscovered.Id);

		// Act
		BuildMonitor.TrackBuild(rediscovered);

		// Assert
		Assert.AreSame(rediscovered, BuildMonitor.BuildSyncCollection[rediscovered.Id].Build, "The build on screen should be the one polled");
	}

	[TestMethod]
	public void TrackingAKnownBuildKeepsItsSync()
	{
		Owner owner = new StubProvider().CreateOwner("ktsu-dev".As<OwnerName>());
		Build build = OnlyBuild(Discover(owner));
		BuildMonitor.TrackBuild(build);
		BuildSync sync = BuildMonitor.BuildSyncCollection[build.Id];

		BuildMonitor.TrackBuild(build);

		Assert.AreSame(sync, BuildMonitor.BuildSyncCollection[build.Id], "Rediscovering the same build should not restart its interval");
	}
}
