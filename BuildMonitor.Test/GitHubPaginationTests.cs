// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor.Test;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using ktsu.Semantics.Strings;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Octokit;
using Octokit.Internal;

/// <summary>
/// The jobs and workflows list calls read one page of GitHub's default 30 and never asked for the next,
/// so a failing matrix job past the 30th was never named and a repository's 31st workflow never got a
/// row (ktsu-dev/BuildMonitor#414). These tests drive a real Octokit client over a stub HTTP client that
/// pages the way GitHub does.
/// </summary>
[TestClass]
public sealed class GitHubPaginationTests
{
	/// <summary>
	/// Serves a list endpoint one page at a time, honouring <c>page</c> and <c>per_page</c> (default 30,
	/// as GitHub), and answers 404 to anything else.
	/// </summary>
	private sealed class PagingHttpClient(string listPath, string itemsProperty, IReadOnlyList<string> items) : IHttpClient
	{
		public List<Uri> Requests { get; } = [];

		public Task<IResponse> Send(IRequest request, CancellationToken cancellationToken, Func<object, object>? preprocessResponseBody = null)
		{
			Uri uri = new(request.BaseAddress, request.Endpoint);
			Requests.Add(uri);
			if (uri.AbsolutePath != listPath)
			{
				return Task.FromResult<IResponse>(new JsonResponse(HttpStatusCode.NotFound, "{\"message\":\"Not Found\"}"));
			}

			System.Collections.Specialized.NameValueCollection query = HttpUtility.ParseQueryString(uri.Query);
			int perPage = Read(query["per_page"], 30);
			int page = Read(query["page"], 1);
			IEnumerable<string> pageItems = items.Skip((page - 1) * perPage).Take(perPage);
			string body = $"{{\"total_count\":{items.Count},\"{itemsProperty}\":[{string.Join(",", pageItems)}]}}";
			return Task.FromResult<IResponse>(new JsonResponse(HttpStatusCode.OK, body));
		}

		private static int Read(string? fromQuery, int fallback) =>
			int.TryParse(fromQuery, CultureInfo.InvariantCulture, out int value) ? value : fallback;

		public void SetRequestTimeout(TimeSpan timeout)
		{
		}

		public void Dispose()
		{
		}
	}

	/// <summary>
	/// A JSON response as GitHub sends it, with no rate-limit headers.
	/// </summary>
	private sealed class JsonResponse(HttpStatusCode statusCode, string body) : IResponse
	{
		public object Body { get; } = body;
		public IReadOnlyDictionary<string, string> Headers { get; } = new Dictionary<string, string>();
		public ApiInfo ApiInfo { get; } = new(new Dictionary<string, Uri>(), [], [], string.Empty, new RateLimit(new Dictionary<string, string>()));
		public HttpStatusCode StatusCode { get; } = statusCode;
		public string ContentType => "application/json";
	}

	private static GitHubClient ClientOver(IHttpClient httpClient) =>
		new(new Connection(
			new ProductHeaderValue("BuildMonitor.Test"),
			GitHubClient.GitHubApiUrl,
			new InMemoryCredentialStore(Credentials.Anonymous),
			httpClient,
			new SimpleJsonSerializer()));

	private static string JobJson(int id, string conclusion) =>
		$"{{\"id\":{id},\"run_id\":1,\"name\":\"job-{id}\",\"status\":\"completed\",\"conclusion\":\"{conclusion}\","
		+ $"\"steps\":[{{\"name\":\"Build\",\"status\":\"completed\",\"conclusion\":\"{conclusion}\",\"number\":1}}]}}";

	private static string WorkflowJson(int id) =>
		$"{{\"id\":{id},\"name\":\"workflow-{id}\",\"path\":\".github/workflows/w{id}.yml\",\"state\":\"active\"}}";

	[TestMethod]
	public async Task AFailingJobPastTheFirstPageIsNamedInTheRunsErrors()
	{
		// Arrange - 31 jobs, only the last of which failed
		List<string> jobs = [.. Enumerable.Range(1, 30).Select(id => JobJson(id, "success")), JobJson(31, "failure")];
		using PagingHttpClient http = new("/repos/o/r/actions/runs/1/jobs", "jobs", jobs);
		GitHubClient client = ClientOver(http);
		Run run = new()
		{
			Id = "1".As<RunId>(),
			Owner = new() { Name = "o".As<OwnerName>() },
			Repository = new() { Name = "r".As<RepositoryName>() },
			Status = RunStatus.Failure,
		};

		// Act
		await GitHub.FetchRunErrorsAsync(client.Actions.Workflows.Jobs, run, new StringEnum<WorkflowRunConclusion>(WorkflowRunConclusion.Failure)).ConfigureAwait(false);

		// Assert
		CollectionAssert.Contains((System.Collections.ICollection)run.Errors, "[job-31] Build", $"Errors were: {string.Join(" | ", run.Errors)}");
	}

	[TestMethod]
	public async Task EveryWorkflowOfARepositoryIsRead()
	{
		// Arrange - more workflows than one page of GitHub's default size
		List<string> workflows = [.. Enumerable.Range(1, 35).Select(WorkflowJson)];
		using PagingHttpClient http = new("/repos/o/r/actions/workflows", "workflows", workflows);
		GitHubClient client = ClientOver(http);

		// Act
		List<Workflow> read = await GitHub.ListAllWorkflowsAsync(client.Actions.Workflows, "o", "r").ConfigureAwait(false);

		// Assert
		Assert.HasCount(35, read);
		CollectionAssert.AreEquivalent(Enumerable.Range(1, 35).Select(id => (long)id).ToList(), read.Select(workflow => workflow.Id).ToList());
	}

	[TestMethod]
	public async Task PagingStopsOnceTheTotalIsRead()
	{
		// Arrange - 250 items at 100 a page
		int calls = 0;

		// Act
		List<int> read = await GitHub.ReadAllPagesAsync<int>(options =>
		{
			calls++;
			int start = ((options.StartPage ?? 1) - 1) * (options.PageSize ?? 30);
			IReadOnlyList<int> page = [.. Enumerable.Range(start, Math.Max(0, Math.Min(options.PageSize ?? 30, 250 - start)))];
			return Task.FromResult((250, page));
		}).ConfigureAwait(false);

		// Assert
		Assert.HasCount(250, read);
		Assert.AreEqual(3, calls);
	}

	[TestMethod]
	public async Task PagingStopsOnAnEmptyPageEvenIfTheTotalSaysMore()
	{
		// Arrange - a total that overstates what the API actually serves
		int calls = 0;

		// Act
		List<int> read = await GitHub.ReadAllPagesAsync<int>(options =>
		{
			calls++;
			IReadOnlyList<int> page = options.StartPage == 1 ? [1, 2, 3] : [];
			return Task.FromResult((10, page));
		}).ConfigureAwait(false);

		// Assert
		Assert.HasCount(3, read);
		Assert.AreEqual(2, calls);
	}
}
