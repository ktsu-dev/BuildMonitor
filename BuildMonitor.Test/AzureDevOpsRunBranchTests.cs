// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor.Test;

using Microsoft.TeamFoundation.Build.WebApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Covers the branch an Azure DevOps run is filed under. A pull-request validation build reports
/// <c>refs/pull/&lt;id&gt;/merge</c> as its source branch, so every such build landed on its own row instead
/// of the branch the pull request proposes (ktsu-dev/BuildMonitor#428).
/// </summary>
[TestClass]
public sealed class AzureDevOpsRunBranchTests
{
	private static Build PullRequestBuild(string sourceBranch, bool? isFork = null)
	{
		Build build = new()
		{
			SourceBranch = "refs/pull/123/merge",
			Reason = BuildReason.PullRequest,
		};
		build.TriggerInfo["pr.sourceBranch"] = sourceBranch;
		build.TriggerInfo["pr.number"] = "123";
		if (isFork.HasValue)
		{
			build.TriggerInfo["pr.isFork"] = isFork.Value ? "True" : "False";
		}

		return build;
	}

	[TestMethod]
	public void APullRequestBuildIsFiledUnderItsSourceBranch()
	{
		Build build = PullRequestBuild("refs/heads/feature/x", isFork: false);

		Assert.AreEqual("feature/x", AzureDevOps.GetRunBranch(build));
	}

	[TestMethod]
	public void APullRequestBuildWithoutAForkFlagIsFiledUnderItsSourceBranch()
	{
		Build build = PullRequestBuild("refs/heads/feature/x");

		Assert.AreEqual("feature/x", AzureDevOps.GetRunBranch(build));
	}

	[TestMethod]
	public void AForkPullRequestKeepsTheMergeRefSoItCannotJoinAnUpstreamRow()
	{
		Build build = PullRequestBuild("refs/heads/main", isFork: true);

		Assert.AreEqual("refs/pull/123/merge", AzureDevOps.GetRunBranch(build));
	}

	[TestMethod]
	public void ACiBuildKeepsItsSourceBranch()
	{
		Build build = new()
		{
			SourceBranch = "refs/heads/main",
			Reason = BuildReason.IndividualCI,
		};

		Assert.AreEqual("main", AzureDevOps.GetRunBranch(build));
	}

	[TestMethod]
	public void ATagBuildIsLeftAsItsRef()
	{
		Build build = new()
		{
			SourceBranch = "refs/tags/v1.2.0",
			Reason = BuildReason.IndividualCI,
		};

		Assert.AreEqual("refs/tags/v1.2.0", AzureDevOps.GetRunBranch(build));
	}

	[TestMethod]
	public void APullRequestBuildWithNoSourceBranchInItsTriggerInfoKeepsTheMergeRef()
	{
		Build build = new()
		{
			SourceBranch = "refs/pull/123/merge",
			Reason = BuildReason.PullRequest,
		};

		Assert.AreEqual("refs/pull/123/merge", AzureDevOps.GetRunBranch(build));
	}
}
