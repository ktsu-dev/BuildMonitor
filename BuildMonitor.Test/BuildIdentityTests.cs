// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor.Test;

using ktsu.Semantics.Strings;

using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Covers the per-row identities of two workflows that share a display name. GitHub doesn't require
/// workflow names to be unique, so keying the context menu and the "updating" dot on the name gave
/// both rows one menu and lit both dots whenever either was polled (ktsu-dev/BuildMonitor#376).
/// </summary>
[TestClass]
public sealed class BuildIdentityTests
{
	private sealed class TestProvider : BuildProvider
	{
		internal override BuildProviderName Name { get; } = "GitHub".As<BuildProviderName>();

		internal override Task UpdateRepositoriesAsync(Owner owner) => Task.CompletedTask;
		internal override Task UpdateBuildsAsync(Repository repository) => Task.CompletedTask;
		internal override Task UpdateBuildAsync(Build build) => Task.CompletedTask;
		internal override Task UpdateRunAsync(Run run) => Task.CompletedTask;
	}

	private static (Build First, Build Second) CreateSameNamedBuilds()
	{
		Owner owner = new TestProvider().CreateOwner("ktsu-dev".As<OwnerName>());
		Repository repository = owner.CreateRepository("BuildMonitor".As<RepositoryName>());
		Build first = repository.CreateBuild("CI".As<BuildName>(), "101".As<BuildId>());
		Build second = repository.CreateBuild("CI".As<BuildName>(), "202".As<BuildId>());
		return (first, second);
	}

	[TestMethod]
	public void SameNamedBuildsGetDifferentContextMenus()
	{
		(Build first, Build second) = CreateSameNamedBuilds();
		BranchName main = "main".As<BranchName>();

		Assert.AreNotEqual(BuildMonitor.ContextMenuId(first, main), BuildMonitor.ContextMenuId(second, main));
	}

	[TestMethod]
	public void SameNamedBuildsGetDifferentRequestKeys()
	{
		(Build first, Build second) = CreateSameNamedBuilds();

		Assert.AreNotEqual(BuildMonitor.BuildRequestKey(first), BuildMonitor.BuildRequestKey(second));
	}

	[TestMethod]
	public void ABuildMatchesOnlyItsOwnRequestsWhenANameIsShared()
	{
		(Build first, Build second) = CreateSameNamedBuilds();
		string firstPoll = BuildMonitor.BuildRequestKey(first);
		string firstRunPoll = $"{firstPoll}/CI #7";

		Assert.IsTrue(BuildMonitor.IsRequestForBuild(firstPoll, BuildMonitor.BuildRequestKey(first)));
		Assert.IsTrue(BuildMonitor.IsRequestForBuild(firstRunPoll, BuildMonitor.BuildRequestKey(first)));
		Assert.IsFalse(BuildMonitor.IsRequestForBuild(firstPoll, BuildMonitor.BuildRequestKey(second)));
		Assert.IsFalse(BuildMonitor.IsRequestForBuild(firstRunPoll, BuildMonitor.BuildRequestKey(second)));
	}
}
