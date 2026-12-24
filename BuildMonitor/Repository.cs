// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor;

using System.Collections.Concurrent;

using ktsu.Semantics.Strings;

internal sealed record class RepositoryName : SemanticString<RepositoryName> { }
internal sealed record class RepositoryId : SemanticString<RepositoryId> { }

internal sealed class Repository
{
	public RepositoryName Name { get; set; } = new();
	public RepositoryId Id { get; set; } = new();
	public Owner Owner { get; set; } = new();
	public bool Enabled { get; set; }
	public bool IsPrivate { get; set; }
	public bool IsArchived { get; set; }
	public bool IsFork { get; set; }
	public ConcurrentDictionary<BuildId, Build> Builds { get; init; } = [];

	/// <summary>
	/// Brings the repository's name in line with what the provider reports now. Providers key
	/// repositories by id, so a renamed repository (or Azure DevOps project) is found again under
	/// its old entry; without this it would keep its old name, and every request would go to a name
	/// that the provider only redirects until someone reuses it (ktsu-dev/BuildMonitor#320).
	/// </summary>
	/// <returns><see langword="true"/> when the name changed.</returns>
	internal bool UpdateName(RepositoryName name)
	{
		if (Name == name)
		{
			return false;
		}

		Name = name;
		return true;
	}

	/// <summary>
	/// Applies every property a provider reports for the repository, including its name.
	/// </summary>
	/// <returns><see langword="true"/> when any property changed.</returns>
	internal bool UpdateProperties(RepositoryName name, bool isPrivate, bool isArchived, bool isFork)
	{
		bool hasChanges = UpdateName(name);
		if (IsPrivate != isPrivate)
		{
			IsPrivate = isPrivate;
			hasChanges = true;
		}
		if (IsArchived != isArchived)
		{
			IsArchived = isArchived;
			hasChanges = true;
		}
		if (IsFork != isFork)
		{
			IsFork = isFork;
			hasChanges = true;
		}

		return hasChanges;
	}

	internal Build CreateBuild(BuildName name) => CreateBuild(name, name.As<BuildId>());
	internal Build CreateBuild(BuildName name, BuildId id)
	{
		return new()
		{
			Name = name,
			Id = id,
			Repository = this,
			Owner = Owner,
			Enabled = true
		};
	}
}
