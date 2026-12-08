using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace Ayn.Tests;

// Startup must ask whether the End User License Agreement was accepted. 1.1.1 shipped for a while with this
// hard-coded to "accepted", so a fresh install skipped the agreement and started everything before the user agreed.
public sealed class AgreementStartupTests
{
	private static string RepoFile(string relative)
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Ayn.sln")))
		{
			dir = dir.Parent;
		}
		Assert.True(dir != null, "Ayn.sln not found above " + AppContext.BaseDirectory);
		return File.ReadAllText(Path.Combine(dir!.FullName, relative));
	}

	[Fact]
	public void Startup_reads_the_real_acceptance()
	{
		string program = RepoFile(Path.Combine("src", "Ayn", "WindowsBuddy", "Program.cs"));
		Assert.Contains("bool eulaAccepted = EulaAgreement.IsAccepted;", program);
		Assert.DoesNotMatch(new Regex(@"eulaAccepted\s*=\s*true\s*;"), program);
	}

	[Fact]
	public void Reminders_start_only_when_the_app_starts()
	{
		string service = RepoFile(Path.Combine("src", "Ayn", "Extras", "AynExtrasService.cs"));
		int ctor = service.IndexOf("private AynExtrasService()", StringComparison.Ordinal);
		int start = service.IndexOf("public void Start()", StringComparison.Ordinal);
		Assert.True(ctor >= 0 && start > ctor, "constructor and Start() not found");
		Assert.DoesNotContain("new System.Threading.Timer", service.Substring(ctor, start - ctor));
	}

	[Fact]
	public void Declining_does_not_save_routine_settings_on_exit()
	{
		string shutdown = RepoFile(Path.Combine("src", "Ayn", "Extras", "AynSafeShutdown.cs"));
		int guard = shutdown.IndexOf("EulaAgreement.IsAccepted", StringComparison.Ordinal);
		int save = shutdown.IndexOf("Config.Save()", StringComparison.Ordinal);
		Assert.True(guard >= 0 && save > guard, "the acceptance check must come before the settings save");
	}
}
