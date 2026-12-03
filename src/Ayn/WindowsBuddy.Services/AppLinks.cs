using System;
using System.Diagnostics;
using WindowsBuddy.Core;

namespace WindowsBuddy.Services;

public static class AppLinks
{






	public const string SupportEmail = "contact@modistudio.online";

	public const string StoreProductId = "9PJ5B1HXNSKV";

	/// <summary>Schemes this app is allowed to open. Anything else (file:, cmd-like or custom handlers) is refused.</summary>
	private static readonly string[] AllowedSchemes = { "https", "http", "ms-settings" };

	public static void Open(string url)
	{
		if (string.IsNullOrWhiteSpace(url) || Array.IndexOf(AllowedSchemes, SchemeOf(url)) < 0)
		{
			TransactionLogger.Warn("Refused to open a link with an unexpected scheme.");
			return;
		}
		try
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(url);
			processStartInfo.UseShellExecute = true;
			Process.Start(processStartInfo);
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("Could not open a link: " + ex.Message);
		}
	}

	private static string SchemeOf(string url)
	{
		int colon = url.IndexOf(':');
		return colon > 0 ? url.Substring(0, colon).Trim().ToLowerInvariant() : "";
	}
}
