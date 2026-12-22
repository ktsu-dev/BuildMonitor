// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor.Test;

using System.Net;

using ktsu.Semantics.Strings;

using Microsoft.TeamFoundation.Core.WebApi;
using Microsoft.VisualStudio.Services.WebApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Covers <see cref="AzureDevOps.ListAllProjectsAsync"/> and <see cref="AzureDevOps.FindProjectAsync"/>. The
/// provider read only the first page of an organization's projects (100 by default), so discovery missed every
/// later project, and an owner naming one was reported as not found (ktsu-dev/BuildMonitor#321).
/// </summary>
[TestClass]
public sealed class AzureDevOpsProjectPagingTests
{
	private static List<TeamProjectReference> Projects(int first, int count) =>
		[.. Enumerable.Range(first, count).Select(i => new TeamProjectReference { Id = Guid.NewGuid(), Name = $"Project {i}" })];

	[TestMethod]
	public async Task EveryPageOfProjectsIsRead()
	{
		// Arrange: 150 projects, served as a page of 100 and a page of 50
		List<TeamProjectReference> firstPage = Projects(0, 100);
		List<TeamProjectReference> secondPage = Projects(100, 50);
		List<string?> requestedTokens = [];

		Task<IPagedList<TeamProjectReference>> GetPage(string? token)
		{
			requestedTokens.Add(token);
			IPagedList<TeamProjectReference> page = token switch
			{
				null => new PagedList<TeamProjectReference>(firstPage, "100"),
				"100" => new PagedList<TeamProjectReference>(secondPage, null),
				_ => throw new AssertFailedException($"Unexpected continuation token '{token}'"),
			};
			return Task.FromResult(page);
		}

		// Act
		List<TeamProjectReference> projects = await AzureDevOps.ListAllProjectsAsync(GetPage).ConfigureAwait(false);

		// Assert
		Assert.HasCount(150, projects);
		CollectionAssert.AreEqual(firstPage.Concat(secondPage).ToList(), projects);
		CollectionAssert.AreEqual(new string?[] { null, "100" }, requestedTokens);
	}

	[TestMethod]
	public async Task ASinglePageIsReadOnce()
	{
		// Arrange
		int requests = 0;
		Task<IPagedList<TeamProjectReference>> GetPage(string? token)
		{
			requests++;
			return Task.FromResult<IPagedList<TeamProjectReference>>(new PagedList<TeamProjectReference>(Projects(0, 3), string.Empty));
		}

		// Act
		List<TeamProjectReference> projects = await AzureDevOps.ListAllProjectsAsync(GetPage).ConfigureAwait(false);

		// Assert
		Assert.HasCount(3, projects);
		Assert.AreEqual(1, requests);
	}

	[TestMethod]
	public async Task ARepeatedContinuationTokenEndsTheListing()
	{
		// Arrange: a server that keeps handing back the same token
		int requests = 0;
		Task<IPagedList<TeamProjectReference>> GetPage(string? token)
		{
			requests++;
			return Task.FromResult<IPagedList<TeamProjectReference>>(new PagedList<TeamProjectReference>(Projects(requests, 1), "same"));
		}

		// Act
		List<TeamProjectReference> projects = await AzureDevOps.ListAllProjectsAsync(GetPage).ConfigureAwait(false);

		// Assert
		Assert.AreEqual(2, requests, "The first page, then the page the token names, and no more");
		Assert.HasCount(2, projects);
	}

	[TestMethod]
	public async Task AProjectThatDoesNotExistIsFoundAsNull()
	{
		// Act
		TeamProject? project = await AzureDevOps.FindProjectAsync(
			() => throw new ProjectDoesNotExistWithNameException("TF200016: The following project does not exist: Missing")).ConfigureAwait(false);

		// Assert
		Assert.IsNull(project);
	}

	[TestMethod]
	public async Task AnExistingProjectIsReturned()
	{
		// Arrange
		TeamProject expected = new() { Id = Guid.NewGuid(), Name = "Project 150" };

		// Act
		TeamProject? project = await AzureDevOps.FindProjectAsync(() => Task.FromResult(expected)).ConfigureAwait(false);

		// Assert
		Assert.AreSame(expected, project);
	}

	[TestMethod]
	public async Task DiscoveryAddsAnOwnerForAProjectPastTheFirstPage()
	{
		// Arrange
		AzureDevOps provider = new();
		List<TeamProjectReference> firstPage = Projects(0, 100);
		List<TeamProjectReference> secondPage = Projects(100, 50);
		Task<IPagedList<TeamProjectReference>> GetPage(string? token) =>
			Task.FromResult<IPagedList<TeamProjectReference>>(token == null
				? new PagedList<TeamProjectReference>(firstPage, "100")
				: new PagedList<TeamProjectReference>(secondPage, null));

		// Act
		await provider.AddDiscoveredProjectsAsync(GetPage).ConfigureAwait(false);

		// Assert
		Assert.HasCount(150, provider.Owners);
		Owner last = provider.Owners["Project 149".As<OwnerName>()];
		Assert.IsTrue(last.Repositories.ContainsKey(secondPage[^1].Id.ToString().As<RepositoryId>()));
	}

	[TestMethod]
	public async Task AnOwnerWhoseProjectExistsGetsItsRepository()
	{
		// Arrange
		AzureDevOps provider = new();
		Owner owner = provider.CreateOwner("Project 150".As<OwnerName>());
		TeamProject project = new() { Id = Guid.NewGuid(), Name = "Project 150" };

		// Act
		await provider.UpdateOwnerProjectAsync(owner, () => Task.FromResult(project)).ConfigureAwait(false);

		// Assert
		Repository repository = owner.Repositories[project.Id.ToString().As<RepositoryId>()];
		Assert.AreEqual("Project 150".As<RepositoryName>(), repository.Name);
		Assert.AreNotEqual(ProviderStatus.Error, provider.Status);
	}

	[TestMethod]
	public async Task AnOwnerWhoseProjectDoesNotExistReportsItNotFound()
	{
		// Arrange
		AzureDevOps provider = new();
		Owner owner = provider.CreateOwner("Missing".As<OwnerName>());

		// Act
		await provider.UpdateOwnerProjectAsync(
			owner, () => throw new ProjectDoesNotExistWithNameException("TF200016: The following project does not exist: Missing")).ConfigureAwait(false);

		// Assert
		Assert.IsEmpty(owner.Repositories);
		Assert.AreEqual(ProviderStatus.Error, provider.Status);
		Assert.Contains("'Missing' not found", provider.StatusMessage);
	}

	[TestMethod]
	public async Task AProjectThatDoesNotExistByIdIsFoundAsNull()
	{
		// Act
		TeamProject? project = await AzureDevOps.FindProjectAsync(
			() => throw new ProjectDoesNotExistException("TF200016: The following project does not exist")).ConfigureAwait(false);

		// Assert
		Assert.IsNull(project);
	}

	[TestMethod]
	public async Task ANotFoundResponseIsFoundAsNull()
	{
		// Act
		TeamProject? project = await AzureDevOps.FindProjectAsync(
			() => throw new VssServiceResponseException(HttpStatusCode.NotFound, "Not Found", null)).ConfigureAwait(false);

		// Assert
		Assert.IsNull(project);
	}

	[TestMethod]
	public async Task AnyOtherFailedResponseStillThrows()
	{
		// The request wrapper handles every other failure, such as an expired token, so the lookup must not swallow it
		await Assert.ThrowsExactlyAsync<VssServiceResponseException>(
			() => AzureDevOps.FindProjectAsync(
				() => throw new VssServiceResponseException(HttpStatusCode.Unauthorized, "Unauthorized", null))).ConfigureAwait(false);
	}
}
