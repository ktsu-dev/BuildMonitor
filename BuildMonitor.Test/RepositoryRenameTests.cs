// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor.Test;

using ktsu.Semantics.Strings;

using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Covers <see cref="Repository.UpdateProperties"/> and <see cref="Repository.UpdateName"/>. Providers find a
/// repository by id, so a renamed repository came back to its existing entry and kept its old name for good: the
/// table and every request kept using a name the provider only redirects until someone reuses it
/// (ktsu-dev/BuildMonitor#320).
/// </summary>
[TestClass]
public sealed class RepositoryRenameTests
{
	private static Repository NewRepository(string name) => new()
	{
		Name = name.As<RepositoryName>(),
		Id = "42".As<RepositoryId>(),
	};

	[TestMethod]
	public void UpdatePropertiesTakesTheNewNameOfARenamedRepository()
	{
		// Arrange
		Repository repository = NewRepository("foo");

		// Act
		bool changed = repository.UpdateProperties("bar".As<RepositoryName>(), isPrivate: false, isArchived: false, isFork: false);

		// Assert
		Assert.IsTrue(changed, "A rename is a change, so the app data is saved");
		Assert.AreEqual("bar".As<RepositoryName>(), repository.Name);
	}

	[TestMethod]
	public void UpdatePropertiesReportsNoChangeWhenNothingChanged()
	{
		// Arrange
		Repository repository = NewRepository("foo");
		repository.IsPrivate = true;

		// Act
		bool changed = repository.UpdateProperties("foo".As<RepositoryName>(), isPrivate: true, isArchived: false, isFork: false);

		// Assert
		Assert.IsFalse(changed);
		Assert.AreEqual("foo".As<RepositoryName>(), repository.Name);
	}

	[TestMethod]
	public void UpdatePropertiesStillSyncsTheOtherProperties()
	{
		// Arrange
		Repository repository = NewRepository("foo");

		// Act
		bool changed = repository.UpdateProperties("foo".As<RepositoryName>(), isPrivate: true, isArchived: true, isFork: true);

		// Assert
		Assert.IsTrue(changed);
		Assert.IsTrue(repository.IsPrivate);
		Assert.IsTrue(repository.IsArchived);
		Assert.IsTrue(repository.IsFork);
	}

	[TestMethod]
	public void UpdateNameTakesTheNewNameOfARenamedProject()
	{
		// Arrange
		Repository repository = NewRepository("Old Project");

		// Act
		bool changed = repository.UpdateName("New Project".As<RepositoryName>());

		// Assert
		Assert.IsTrue(changed);
		Assert.AreEqual("New Project".As<RepositoryName>(), repository.Name);
		Assert.IsFalse(repository.UpdateName("New Project".As<RepositoryName>()), "The same name again is no change");
	}

	[TestMethod]
	public void ARenamedAzureDevOpsProjectKeepsItsEntryAndTakesTheNewName()
	{
		// Arrange
		AzureDevOps provider = new();
		Owner owner = provider.CreateOwner("Old Project".As<OwnerName>());
		RepositoryId projectId = "6ce954b1-ce1f-45d1-b94d-e6bf2464ba2c".As<RepositoryId>();
		Repository added = provider.TrackProject(owner, projectId, "Old Project".As<RepositoryName>());

		// Act
		Repository renamed = provider.TrackProject(owner, projectId, "New Project".As<RepositoryName>());

		// Assert
		Assert.AreSame(added, renamed, "The project is found again by id, not added a second time");
		Assert.HasCount(1, owner.Repositories);
		Assert.AreEqual("New Project".As<RepositoryName>(), renamed.Name);
	}

	[TestMethod]
	public void ANewAzureDevOpsProjectIsAddedUnderItsName()
	{
		// Arrange
		AzureDevOps provider = new();
		Owner owner = provider.CreateOwner("Project".As<OwnerName>());

		// Act
		Repository repository = provider.TrackProject(owner, "1".As<RepositoryId>(), "Project".As<RepositoryName>());

		// Assert
		Assert.AreSame(repository, owner.Repositories["1".As<RepositoryId>()]);
		Assert.AreEqual("Project".As<RepositoryName>(), repository.Name);
	}
}
