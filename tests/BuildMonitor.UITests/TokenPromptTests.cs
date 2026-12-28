// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.BuildMonitor.UITests;

using Hexa.NET.ImGui;

using ktsu.BuildMonitor.UITests.Gallery;
using ktsu.ImGui.App.Testing;
using ktsu.Semantics.Strings;

/// <summary>
/// The "Set Token" and "Set Owner Token" prompts, which take personal access tokens.
/// </summary>
/// <remarks>
/// Both prompts were plain text inputs, so they showed the token while it was typed or pasted, and
/// kept only its first 99 bytes (#381).
/// </remarks>
[TestClass]
public sealed class TokenPromptTests
{
	private static GitHub GitHubProvider => (GitHub)BuildMonitor.AppData.BuildProviders[GitHub.BuildProviderName];

	private static Owner GitHubOwner => GitHubProvider.Owners[GallerySeed.GitHubOwner.As<OwnerName>()];

	/// <summary>
	/// Two different tokens of the same length draw the same pixels: what is shown is a mask, not
	/// the token. The old prompts drew <c>WWWW</c> and <c>iiii</c> as themselves.
	/// </summary>
	[TestMethod]
	public void TheOwnerTokenIsMaskedWhileItIsTyped()
	{
		using AppGallery.GalleryEnvironment environment = new();
		using ImGuiAppHarness harness = environment.Start();

		CapturedFrame wide = CaptureTyped(harness, () => GitHubProvider.RequestOwnerTokenPopup(GitHubOwner), new string('W', 24));
		CapturedFrame narrow = CaptureTyped(harness, () => GitHubProvider.RequestOwnerTokenPopup(GitHubOwner), new string('i', 24));

		Assert.AreEqual(0, CountDifferingPixels(wide, narrow), "The owner token prompt drew the typed characters rather than a mask.");
	}

	[TestMethod]
	public void TheProviderTokenIsMaskedWhileItIsTyped()
	{
		using AppGallery.GalleryEnvironment environment = new();
		using ImGuiAppHarness harness = environment.Start();

		CapturedFrame wide = CaptureTyped(harness, GitHubProvider.RequestTokenPopup, new string('W', 24));
		CapturedFrame narrow = CaptureTyped(harness, GitHubProvider.RequestTokenPopup, new string('i', 24));

		Assert.AreEqual(0, CountDifferingPixels(wide, narrow), "The provider token prompt drew the typed characters rather than a mask.");
	}

	[TestMethod]
	public void AnOwnerTokenLongerThanAHundredBytesIsStoredWhole()
	{
		using AppGallery.GalleryEnvironment environment = new();
		using ImGuiAppHarness harness = environment.Start();
		string token = "github_pat_" + new string('x', 189);

		EnterToken(harness, () => GitHubProvider.RequestOwnerTokenPopup(GitHubOwner), token);

		Assert.AreEqual(token, GitHubOwner.Token.ToString(), "The stored owner token was cut short.");
	}

	[TestMethod]
	public void AProviderTokenLongerThanAHundredBytesIsStoredWhole()
	{
		using AppGallery.GalleryEnvironment environment = new();
		using ImGuiAppHarness harness = environment.Start();
		string token = "github_pat_" + new string('y', 189);

		EnterToken(harness, GitHubProvider.RequestTokenPopup, token);

		Assert.AreEqual(token, TokenStorage.Read(GitHubProvider.TokenPersona).ToString(), "The stored provider token was cut short.");
	}

	/// <summary>
	/// A dismissed prompt keeps nothing: reopened, it starts empty, so confirming it stores nothing
	/// rather than the token typed the first time.
	/// </summary>
	[TestMethod]
	public void AReopenedOwnerTokenPromptStartsEmpty()
	{
		using AppGallery.GalleryEnvironment environment = new();
		using ImGuiAppHarness harness = environment.Start();

		_ = CaptureTyped(harness, () => GitHubProvider.RequestOwnerTokenPopup(GitHubOwner), "ghp_typed_then_dismissed");
		EnterToken(harness, () => GitHubProvider.RequestOwnerTokenPopup(GitHubOwner), string.Empty);

		Assert.IsFalse(GitHubOwner.HasToken, "The reopened prompt still held the token typed before it was dismissed.");
	}

	private static CapturedFrame CaptureTyped(ImGuiAppHarness harness, Action open, string token)
	{
		harness.Step(2);
		open();
		harness.Step(3);
		harness.Keyboard.Type(token);
		harness.Step(1);
		CapturedFrame frame = harness.Capture();

		// Dismiss without confirming, so the next showing starts over.
		harness.Keyboard.Press(ImGuiKey.Escape, false, false, false);
		harness.Step(3);
		return frame;
	}

	private static void EnterToken(ImGuiAppHarness harness, Action open, string token)
	{
		harness.Step(2);
		open();
		harness.Step(3);

		if (token.Length > 0)
		{
			harness.Keyboard.Type(token);
		}

		harness.Keyboard.Press(ImGuiKey.Enter, false, false, false);
		harness.Step(3);
	}

	private static int CountDifferingPixels(CapturedFrame first, CapturedFrame second)
	{
		Assert.AreEqual(first.Width, second.Width);
		Assert.AreEqual(first.Height, second.Height);

		int differing = 0;
		for (int y = 0; y < first.Height; y++)
		{
			for (int x = 0; x < first.Width; x++)
			{
				if (first.GetPixel(x, y) != second.GetPixel(x, y))
				{
					differing++;
				}
			}
		}

		return differing;
	}
}
