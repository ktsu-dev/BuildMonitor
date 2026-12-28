// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor;

using System.Collections.Concurrent;
using System.Text.Json.Serialization;

using Hexa.NET.ImGui;

using ktsu.CredentialCache;
using ktsu.ImGui.Popups;
using ktsu.ImGuiCredentialPopups;
using ktsu.Semantics.Strings;

/// <summary>
/// Represents the name of a build provider.
/// </summary>
public sealed record class BuildProviderName : SemanticString<BuildProviderName> { }
/// <summary>
/// Represents the account ID of a build provider.
/// </summary>
public sealed record class BuildProviderAccountId : SemanticString<BuildProviderAccountId> { }
/// <summary>
/// Represents the token of a build provider.
/// </summary>
public sealed record class BuildProviderToken : SemanticString<BuildProviderToken> { }

/// <summary>
/// Represents the operational status of a build provider.
/// </summary>
internal enum ProviderStatus
{
	/// <summary>Provider is operating normally.</summary>
	OK,
	/// <summary>Provider is rate limited.</summary>
	RateLimited,
	/// <summary>Provider authentication failed.</summary>
	AuthFailed,
	/// <summary>Provider encountered an error.</summary>
	Error
}

[JsonDerivedType(typeof(GitHub), nameof(GitHub))]
[JsonDerivedType(typeof(AzureDevOps), nameof(AzureDevOps))]
[JsonPolymorphic]
internal abstract class BuildProvider
{
	internal abstract BuildProviderName Name { get; }
	[JsonInclude]
	internal BuildProviderAccountId AccountId { get; set; } = new();

	/// <summary>
	/// The provider token as earlier versions persisted it: plaintext, in the app data file.
	/// </summary>
	/// <remarks>
	/// Retained under its original JSON name only so <see cref="TokenStorage.MigrateLegacyTokens"/>
	/// can move an existing token into the OS secret store and blank it here. Nothing writes a token
	/// here any more.
	/// </remarks>
	[JsonInclude]
	[JsonPropertyName("Token")]
	internal BuildProviderToken LegacyToken { get; set; } = new();

	/// <summary>
	/// The persona this provider's token is stored under.
	/// </summary>
	[JsonIgnore]
	internal PersonaGUID TokenPersona => TokenStorage.ProviderPersona(Name);

	/// <summary>
	/// The provider-level access token, held in the OS secret store rather than the app data file.
	/// </summary>
	[JsonIgnore]
	protected BuildProviderToken Token => TokenStorage.Read(TokenPersona);

	/// <summary>
	/// Stores the provider token the user entered, and reports whether it was stored.
	/// </summary>
	/// <param name="token">The token to store.</param>
	/// <returns><see langword="false"/> when the secret store refused the write.</returns>
	internal bool SetProviderToken(BuildProviderToken token) =>
		ReportTokenWrite(TokenStorage.Write(TokenPersona, token), "Set provider token", "save the provider token");

	/// <summary>
	/// Stores or clears an owner's token at the user's request, and reports whether it was stored.
	/// </summary>
	/// <param name="owner">The owner whose token is set.</param>
	/// <param name="token">The token to store, or an empty token to clear it.</param>
	/// <returns><see langword="false"/> when the secret store refused the write.</returns>
	internal bool SetOwnerToken(Owner owner, BuildProviderToken token)
	{
		Ensure.NotNull(owner);
		Ensure.NotNull(token);
		return token.IsEmpty()
			? ReportTokenWrite(owner.TrySetToken(token), $"Cleared token for owner {owner.Name}", $"clear the token for owner {owner.Name}")
			: ReportTokenWrite(owner.TrySetToken(token), $"Set token for owner {owner.Name}", $"save the token for owner {owner.Name}");
	}

	/// <summary>
	/// Reports the outcome of a token write the user asked for. <see cref="TokenStorage"/> logs an
	/// unavailable store only once per process, because tokens are read on every poll, and that one
	/// error has usually scrolled out of the log by the time the user sets a token. A write the user
	/// asked for therefore reports its own failure, every time, and success is logged only when the
	/// token was actually stored (ktsu-dev/BuildMonitor#402).
	/// </summary>
	private bool ReportTokenWrite(bool written, string done, string attempted)
	{
		if (written)
		{
			Log.Info($"{Name}: {done}");
			return true;
		}

		string message = $"{Strings.SecretStoreUnavailableMessage} Could not {attempted}.";
		Log.Error($"{Name}: {message}");
		SetStatus(ProviderStatus.Error, message);
		return false;
	}

	[JsonInclude]
	internal ConcurrentDictionary<OwnerName, Owner> Owners { get; init; } = [];
	private bool ShouldShowAccountIdPopup { get; set; }
	private bool ShouldShowTokenPopup { get; set; }
	private bool ShouldShowAddOwnerPopup { get; set; }
	private ImGuiPopups.InputString PopupInputString { get; } = new();

	/// <summary>
	/// The "Set Token" prompt. A <see cref="TokenPopup"/> rather than an
	/// <see cref="ImGuiPopups.InputString"/>, which drew the token in clear text while it was typed
	/// or pasted and kept only its first 99 bytes: this one masks the field, takes up to 4096 bytes,
	/// and clears it on confirm and on dismiss.
	/// </summary>
	private TokenPopup PopupToken { get; } = new();
	/// <summary>
	/// Base delay between requests when not rate limited.
	/// </summary>
	protected static TimeSpan BaseRequestDelay { get; } = TimeSpan.FromMilliseconds(500);

	/// <summary>
	/// Current delay between requests. Increases during rate limiting and resets after recovery.
	/// </summary>
	protected TimeSpan RateLimitSleep { get; set; } = BaseRequestDelay;

	/// <summary>
	/// Current operational status of the provider.
	/// </summary>
	[JsonIgnore]
	internal ProviderStatus Status { get; private set; } = ProviderStatus.OK;

	/// <summary>
	/// Timestamp when the status was last changed.
	/// </summary>
	[JsonIgnore]
	internal DateTimeOffset StatusTimestamp { get; private set; } = DateTimeOffset.UtcNow;

	/// <summary>
	/// Human-readable message describing the current status.
	/// </summary>
	[JsonIgnore]
	internal string StatusMessage { get; private set; } = string.Empty;

	/// <summary>
	/// Counts calls to <see cref="SetStatus"/>, so a request wrapper can tell whether the work it ran
	/// reported a status of its own that a blanket <see cref="ClearStatus"/> would overwrite.
	/// </summary>
	[JsonIgnore]
	internal int StatusSetCount => statusSetCount;

	private int statusSetCount;

	/// <summary>
	/// When rate limited, the time when the rate limit resets.
	/// </summary>
	[JsonIgnore]
	internal DateTimeOffset? RateLimitResetTime { get; private set; }

	/// <summary>
	/// Remaining requests in the current rate limit window (from successful responses).
	/// </summary>
	[JsonIgnore]
	protected int? RateLimitBudgetRemaining { get; private set; }

	/// <summary>
	/// Total rate limit for the current window (from successful responses).
	/// </summary>
	[JsonIgnore]
	protected int? RateLimitBudgetLimit { get; private set; }

	/// <summary>
	/// When the current rate limit window resets (from successful responses).
	/// </summary>
	[JsonIgnore]
	protected DateTimeOffset? RateLimitBudgetResetTime { get; private set; }

	/// <summary>
	/// Gets a display string showing the current rate limit consumption (e.g., "4532/5000").
	/// Returns null if rate limit info is not available.
	/// </summary>
	[JsonIgnore]
	internal string? RateLimitDisplay
	{
		get
		{
			if (!RateLimitBudgetRemaining.HasValue || !RateLimitBudgetLimit.HasValue)
			{
				return null;
			}

			return $"{RateLimitBudgetRemaining.Value}/{RateLimitBudgetLimit.Value}";
		}
	}

	/// <summary>
	/// Gets a detailed rate limit status string including reset time.
	/// </summary>
	[JsonIgnore]
	internal string? RateLimitDetailedStatus
	{
		get
		{
			if (!RateLimitBudgetRemaining.HasValue || !RateLimitBudgetLimit.HasValue)
			{
				return null;
			}

			string status = $"{Strings.RateLimitBudget}: {RateLimitBudgetRemaining.Value}/{RateLimitBudgetLimit.Value}";

			if (RateLimitBudgetResetTime.HasValue)
			{
				TimeSpan timeUntilReset = RateLimitBudgetResetTime.Value - DateTimeOffset.UtcNow;
				if (timeUntilReset > TimeSpan.Zero)
				{
					status += $" ({Strings.ResetsIn} {FormatTimeSpan(timeUntilReset)})";
				}
			}

			return status;
		}
	}

	/// <summary>
	/// Minimum delay between requests even when budget is plentiful.
	/// </summary>
	protected static TimeSpan MinRequestDelay { get; } = TimeSpan.FromMilliseconds(100);

	/// <summary>
	/// Controls the maximum number of concurrent requests to this provider.
	/// </summary>
	private const int MaxConcurrentRequests = 5;

	/// <summary>
	/// Semaphore to limit concurrent requests to this provider.
	/// </summary>
	internal SemaphoreSlim RequestSemaphore { get; } = new(MaxConcurrentRequests, MaxConcurrentRequests);

	internal Owner CreateOwner(OwnerName name)
	{
		return new()
		{
			Name = name,
			BuildProvider = this,
			Enabled = true
		};
	}

	internal virtual void ShowMenu()
	{
		if (ImGui.BeginMenu(Name))
		{
			if (ImGui.MenuItem(Strings.SetCredentials))
			{
				ShouldShowAccountIdPopup = true;
			}

			if (ImGui.MenuItem(Strings.AddOwner))
			{
				ShouldShowAddOwnerPopup = true;
			}

			ImGui.EndMenu();
		}
	}

	protected void TriggerCredentialsPopup() => ShouldShowAccountIdPopup = true;

	protected void TriggerAddOwnerPopup() => ShouldShowAddOwnerPopup = true;

	internal virtual void Tick()
	{
		if (ShouldShowAccountIdPopup)
		{
			PopupInputString.Open(Strings.SetAccountId, Strings.AccountId, AccountId, (result) =>
			{
				AccountId = result.As<BuildProviderAccountId>();
				BuildMonitor.QueueSaveAppData();
				ShouldShowTokenPopup = true;
			});
			ShouldShowAccountIdPopup = false;
		}
		else if (ShouldShowTokenPopup)
		{
			PopupToken.Open(Strings.SetToken, Strings.Token, (credential) =>
			{
				_ = SetProviderToken(ToToken(credential));
				BuildMonitor.QueueSaveAppData();
			});
			ShouldShowTokenPopup = false;
		}
		else if (ShouldShowAddOwnerPopup)
		{
			PopupInputString.Open(Strings.AddOwner, Strings.OwnerName, string.Empty, (result) =>
			{
				OwnerName ownerName = result.As<OwnerName>();
				if (Owners.TryAdd(ownerName, CreateOwner(ownerName)))
				{
					BuildMonitor.QueueSaveAppData();
				}
			});
			ShouldShowAddOwnerPopup = false;
		}

		_ = PopupInputString.ShowIfOpen();
		_ = PopupToken.ShowIfOpen();
	}

	/// <summary>
	/// Opens the "Set Token" prompt on the next tick, as the second step of "Set Credentials" does.
	/// </summary>
	internal void RequestTokenPopup() => ShouldShowTokenPopup = true;

	/// <summary>
	/// Reads the token a <see cref="TokenPopup"/> confirmed.
	/// </summary>
	/// <param name="credential">The credential the popup produced.</param>
	/// <returns>The token, or an empty token if the credential carries none.</returns>
	protected static BuildProviderToken ToToken(Credential credential) =>
		credential is CredentialWithToken withToken
			? withToken.Token.ToString().As<BuildProviderToken>()
			: new();

	internal void OnAuthenticationFailure()
	{
		Log.Error($"{Name}: Authentication failed - credentials cleared");
		AccountId = new();
		_ = TokenStorage.Write(TokenPersona, new());
		SetStatus(ProviderStatus.AuthFailed, Strings.AuthFailedMessage);
		BuildMonitor.QueueSaveAppData();
	}

	protected void OnRateLimitExceeded(DateTimeOffset? resetTime = null)
	{
		RateLimitResetTime = resetTime;

		string message;
		if (resetTime.HasValue)
		{
			// Calculate time until reset with a small buffer (5 seconds) for clock skew
			TimeSpan timeUntilReset = resetTime.Value - DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
			if (timeUntilReset > TimeSpan.Zero)
			{
				message = $"{Strings.RateLimitedMessage} {Strings.ResetsAt}: {resetTime.Value.ToLocalTime():HH:mm:ss} ({Strings.WaitingFor} {FormatTimeSpan(timeUntilReset)})";
				Log.Warning($"{Name}: Rate limited - resets at {resetTime.Value.ToLocalTime():HH:mm:ss} (waiting {FormatTimeSpan(timeUntilReset)})");
			}
			else
			{
				// Reset time already passed, use minimal delay
				message = $"{Strings.RateLimitedMessage} {Strings.ResetsAt}: {resetTime.Value.ToLocalTime():HH:mm:ss} ({Strings.ResetImminent})";
				Log.Warning($"{Name}: Rate limited - reset imminent");
			}
		}
		else
		{
			// No reset time available, use incremental backoff
			RateLimitSleep += TimeSpan.FromMilliseconds(500);
			message = $"{Strings.RateLimitedMessage} {Strings.Delay}: {RateLimitSleep.TotalMilliseconds}ms";
			Log.Warning($"{Name}: Rate limited - using backoff delay of {RateLimitSleep.TotalMilliseconds}ms");
		}
		SetStatus(ProviderStatus.RateLimited, message);
	}

	/// <summary>
	/// Updates the rate limit budget information from a successful API response.
	/// This enables pre-emptive pacing to avoid hitting rate limits.
	/// </summary>
	/// <param name="remaining">Remaining requests in the current window.</param>
	/// <param name="limit">Total requests allowed in the window.</param>
	/// <param name="resetTime">When the rate limit window resets.</param>
	protected void UpdateRateLimitBudget(int remaining, int limit, DateTimeOffset resetTime)
	{
		RateLimitBudgetRemaining = remaining;
		RateLimitBudgetLimit = limit;
		RateLimitBudgetResetTime = resetTime;
	}

	/// <summary>
	/// Gets the appropriate wait time before making the next request.
	/// Uses adaptive pacing based on remaining budget, or waits for reset if rate limited.
	/// </summary>
	/// <returns>The time to wait before the next request.</returns>
	/// <remarks>
	/// The wait follows <see cref="RateLimitResetTime"/>, not the displayed <see cref="Status"/>: a
	/// status set by another request while the limit is in force must not end the wait early
	/// (ktsu-dev/BuildMonitor#419).
	/// </remarks>
	protected internal TimeSpan GetRateLimitWaitTime()
	{
		// If rate limited with a known reset time, wait until reset
		if (RateLimitResetTime.HasValue)
		{
			// Calculate time until reset with a small buffer (5 seconds) for clock skew
			TimeSpan timeUntilReset = RateLimitResetTime.Value - DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);

			if (timeUntilReset > TimeSpan.Zero)
			{
				// Cap the wait time at 10 minutes to avoid extremely long waits
				TimeSpan maxWait = TimeSpan.FromMinutes(10);
				return timeUntilReset > maxWait ? maxWait : timeUntilReset;
			}
		}

		// Use adaptive pacing based on remaining budget
		TimeSpan pacedDelay = CalculateAdaptivePacing();
		return pacedDelay > RateLimitSleep ? pacedDelay : RateLimitSleep;
	}

	/// <summary>
	/// Calculates an adaptive delay based on remaining rate limit budget.
	/// Spreads requests evenly across the remaining time window.
	/// </summary>
	private TimeSpan CalculateAdaptivePacing()
	{
		// Need budget info to calculate pacing
		if (!RateLimitBudgetRemaining.HasValue || !RateLimitBudgetResetTime.HasValue)
		{
			return BaseRequestDelay;
		}

		int remaining = RateLimitBudgetRemaining.Value;
		DateTimeOffset resetTime = RateLimitBudgetResetTime.Value;
		TimeSpan timeUntilReset = resetTime - DateTimeOffset.UtcNow;

		// If reset time has passed or is imminent, use minimum delay
		if (timeUntilReset <= TimeSpan.Zero)
		{
			return MinRequestDelay;
		}

		// If we have no remaining requests, we should be rate limited
		if (remaining <= 0)
		{
			return timeUntilReset;
		}

		// Reserve some budget for unexpected requests (keep 10% or at least 50 requests)
		int reservedBudget = Math.Max(50, (RateLimitBudgetLimit ?? 5000) / 10);
		int usableBudget = Math.Max(1, remaining - reservedBudget);

		// Calculate delay to spread remaining budget across the time window
		// Add a small multiplier (1.1) to be slightly conservative
		double delayMs = timeUntilReset.TotalMilliseconds / usableBudget * 1.1;

		// Clamp between minimum delay and a reasonable maximum (30 seconds)
		delayMs = Math.Clamp(delayMs, MinRequestDelay.TotalMilliseconds, 30000);

		return TimeSpan.FromMilliseconds(delayMs);
	}

	/// <summary>
	/// Checks if we are currently rate limited and should skip making requests.
	/// Returns true if rate limited and reset time is in the future.
	/// </summary>
	protected bool IsRateLimitedWithPendingReset()
	{
		if (Status != ProviderStatus.RateLimited || !RateLimitResetTime.HasValue)
		{
			return false;
		}

		return RateLimitResetTime.Value > DateTimeOffset.UtcNow;
	}

	/// <summary>
	/// The percentage of budget remaining below which we enter "low budget" mode.
	/// In low budget mode, only high-priority requests are processed.
	/// </summary>
	private const double LowBudgetThreshold = 0.15; // 15% of budget remaining

	/// <summary>
	/// The percentage of budget remaining below which we enter "critical budget" mode.
	/// In critical mode, even medium-priority requests are skipped.
	/// </summary>
	private const double CriticalBudgetThreshold = 0.05; // 5% of budget remaining

	/// <summary>
	/// Gets the current budget percentage (0.0 to 1.0).
	/// Returns 1.0 if budget info is not available (assume full budget).
	/// </summary>
	[JsonIgnore]
	internal double BudgetPercentage
	{
		get
		{
			if (!RateLimitBudgetRemaining.HasValue || !RateLimitBudgetLimit.HasValue || RateLimitBudgetLimit.Value == 0)
			{
				return 1.0;
			}
			return (double)RateLimitBudgetRemaining.Value / RateLimitBudgetLimit.Value;
		}
	}

	/// <summary>
	/// Returns true if budget is low and we should skip low-priority requests.
	/// </summary>
	[JsonIgnore]
	internal bool IsLowBudget => BudgetPercentage < LowBudgetThreshold;

	/// <summary>
	/// Returns true if budget is critically low and we should only process high-priority requests.
	/// </summary>
	[JsonIgnore]
	internal bool IsCriticalBudget => BudgetPercentage < CriticalBudgetThreshold;

	/// <summary>
	/// Gets the maximum allowed priority for requests given the current budget.
	/// </summary>
	[JsonIgnore]
	internal RequestPriority MaxAllowedPriority
	{
		get
		{
			if (IsCriticalBudget)
			{
				return RequestPriority.High;
			}
			if (IsLowBudget)
			{
				return RequestPriority.Medium;
			}
			return RequestPriority.Low;
		}
	}

	private static string FormatTimeSpan(TimeSpan timeSpan)
	{
		if (timeSpan.TotalHours >= 1)
		{
			return $"{(int)timeSpan.TotalHours}h {timeSpan.Minutes}m";
		}
		if (timeSpan.TotalMinutes >= 1)
		{
			return $"{(int)timeSpan.TotalMinutes}m {timeSpan.Seconds}s";
		}
		return $"{(int)timeSpan.TotalSeconds}s";
	}

	/// <summary>
	/// Sets the provider status with a message.
	/// </summary>
	protected void SetStatus(ProviderStatus status, string message)
	{
		Status = status;
		StatusMessage = message;
		StatusTimestamp = DateTimeOffset.UtcNow;
		_ = Interlocked.Increment(ref statusSetCount);
	}

	/// <summary>
	/// Clears the provider status back to OK after a successful request.
	/// Resets rate limit sleep time back to base value if recovering from rate limiting.
	/// </summary>
	/// <remarks>
	/// A rate limit whose reset time is still ahead is kept. Several requests are in flight at once,
	/// and one sent before the limit was recorded can succeed after it. Clearing the limit then
	/// resumed polling while GitHub was still refusing requests, which is how a secondary limit's
	/// <c>Retry-After</c> was lost (ktsu-dev/BuildMonitor#419).
	/// </remarks>
	protected void ClearStatus()
	{
		bool resetPending = RateLimitResetTime.HasValue && RateLimitResetTime.Value > DateTimeOffset.UtcNow;
		if (resetPending && Status == ProviderStatus.RateLimited)
		{
			return;
		}

		if (Status != ProviderStatus.OK)
		{
			// Reset rate limit sleep back to base value when recovering from rate limiting
			if (Status == ProviderStatus.RateLimited)
			{
				RateLimitSleep = BaseRequestDelay;
			}

			Status = ProviderStatus.OK;
			StatusMessage = string.Empty;
			StatusTimestamp = DateTimeOffset.UtcNow;
		}

		if (!resetPending)
		{
			RateLimitResetTime = null;
		}
	}

	internal void ClearData()
	{
		foreach ((OwnerName _, Owner owner) in Owners)
		{
			owner.Repositories.Clear();
		}
	}

	internal abstract Task UpdateRepositoriesAsync(Owner owner);
	internal abstract Task UpdateBuildsAsync(Repository repository);
	internal abstract Task UpdateBuildAsync(Build build);
	internal abstract Task UpdateRunAsync(Run run);
}
