using System;
using System.Diagnostics;
using WindowsBuddy.Core;

namespace WindowsBuddy.Services;

public static class AppLinks
{






	public const string SupportEmail = "contact@modistudio.online";

	public const string StoreProductId = "9PJ5B1HXNSKV";

	public static void Open(string url)
	{
		try
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(url);
			processStartInfo.UseShellExecute = true;
			Process.Start(processStartInfo);
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("Could not open " + url + ": " + ex.Message);
		}
	}
}
