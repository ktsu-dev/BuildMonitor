// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor.Test;

using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;

using ktsu.CredentialCache.Storage;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Octokit;

using CredentialCache = ktsu.CredentialCache.CredentialCache;

/// <summary>
/// Covers a rate limit recorded while other requests are in flight. Every successful request cleared
/// the status, rate limit included, so a request sent before a secondary limit and answered after it
/// wiped the limit's <c>Retry-After</c>, and polling resumed while GitHub was still refusing requests
/// (ktsu-dev/BuildMonitor#419).
/// </summary>
[TestClass]
public sealed class GitHubInFlightRateLimitTests
{
	private CredentialCache Cache { get; set; } = null!;

	[TestInitialize]
	public void SetUp()
	{
		Cache = new CredentialCache(new InMemoryCredentialStore());
		TokenStorage.UseCache(Cache);
	}

	[TestCleanup]
	public void TearDown()
	{
		TokenStorage.UseCache(null);
		Cache.Dispose();
	}

	private sealed class FakeResponse(HttpStatusCode statusCode, IReadOnlyDictionary<string, string> headers) : IResponse
	{
		public object Body => "{}";
		public IReadOnlyDictionary<string, string> Headers { get; } = headers;
		public ApiInfo ApiInfo => null!;
		public HttpStatusCode StatusCode { get; } = statusCode;
		public string ContentType => "application/json";
	}

	private static ApiException SecondaryLimit(int retryAfterSeconds) =>
		new(new FakeResponse(HttpStatusCode.TooManyRequests, new Dictionary<string, string>
		{
			["Retry-After"] = retryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
		}));

	/// <summary>
	/// Request A is in flight when request B is refused with <c>Retry-After: 120</c>. A then succeeds.
	/// </summary>
	/// <returns>The provider after both requests have returned.</returns>
	private static async Task<GitHub> RunAnInFlightSuccessAcrossASecondaryLimit()
	{
		GitHub provider = new();
		TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
		TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

		Task<bool> inFlight = provider.MakeGitHubRequestAsync("test/a", async () =>
		{
			started.SetResult();
			await release.Task.ConfigureAwait(false);
		});
		await started.Task.ConfigureAwait(false);

		bool refused = await provider.MakeGitHubRequestAsync("test/b", () => Task.FromException(SecondaryLimit(120))).ConfigureAwait(false);
		Assert.IsFalse(refused);
		Assert.AreEqual(ProviderStatus.RateLimited, provider.Status, "B's refusal should record the limit");

		release.SetResult();
		Assert.IsTrue(await inFlight.ConfigureAwait(false));
		return provider;
	}

	[TestMethod]
	public async Task ARequestThatWasInFlightKeepsTheRateLimitWhenItSucceeds()
	{
		GitHub provider = await RunAnInFlightSuccessAcrossASecondaryLimit().ConfigureAwait(false);

		Assert.AreEqual(ProviderStatus.RateLimited, provider.Status, "A's success must not clear a limit that is still in force");
		Assert.IsTrue(
			provider.RateLimitResetTime is { } resetTime && resetTime > DateTimeOffset.UtcNow.AddSeconds(100),
			"The limit's reset should still be about 120 s away");
	}

	[TestMethod]
	public async Task TheNextRequestStillWaitsForTheRetryAfter()
	{
		GitHub provider = await RunAnInFlightSuccessAcrossASecondaryLimit().ConfigureAwait(false);

		Assert.IsGreaterThan(TimeSpan.FromSeconds(100), provider.GetRateLimitWaitTime());
	}
}
