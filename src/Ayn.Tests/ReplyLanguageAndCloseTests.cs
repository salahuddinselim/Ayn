using System.Linq;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>The reply language is locked to the Speech language setting, and the system prompt no longer conflicts with it.</summary>
public class ReplyLanguageLockTests
{
    [Fact]
    public void BanglaLock_RepliesOnlyInBengaliScript()
    {
        var rule = VoiceLanguageRules.ReplyRule(VoiceLanguageRules.Bangla);
        Assert.Contains("Reply only in Bengali script", rule);
        Assert.Contains("Never switch language partway through a reply", rule);
    }

    [Fact]
    public void EnglishLock_RepliesOnlyInEnglish()
    {
        Assert.Contains("Reply only in English", VoiceLanguageRules.ReplyRule(VoiceLanguageRules.English));
    }

    [Theory]
    [InlineData("auto")]
    [InlineData("")]
    [InlineData("klingon")]
    public void AutoOrUnknown_KeepsTheUsersLanguage(string value)
    {
        var rule = VoiceLanguageRules.ReplyRule(value);
        Assert.Contains("language and script the user writes", rule);
        Assert.DoesNotContain("Reply only", rule);
    }

    [Fact]
    public void BasePrompt_NoLongerConflictsWithALockedLanguage()
    {
        Assert.DoesNotContain("Reply in the same language", VoiceAssistant.VoiceSystemPrompt);
        Assert.Contains("say so plainly instead of guessing", VoiceAssistant.VoiceSystemPrompt);
    }
}

/// <summary>Closing an app matches exact process names or aliases, closes every window, and logs names without quotes.</summary>
public class CloseAppMatchingTests
{
    private static RunningApp P(int pid, string name, bool window = true) => new(pid, name, window);

    [Fact]
    public void AnAlias_MatchesTheRealProcess()
    {
        var plan = CloseAppPlanner.Plan("microsoft edge", new[] { P(1, "msedge"), P(2, "notepad") });
        Assert.Equal(CloseOutcome.Close, plan.Outcome);
        Assert.Equal(1, plan.App.Pid);
    }

    [Fact]
    public void EveryWindowedProcessOfTheApp_IsTargeted()
    {
        var plan = CloseAppPlanner.Plan("chrome", new[] { P(1, "chrome"), P(2, "chrome"), P(3, "chrome", window: false) });
        Assert.Equal(CloseOutcome.Close, plan.Outcome);
        Assert.Equal(new[] { 1, 2 }, plan.Targets.Select(t => t.Pid).ToArray());
    }

    [Fact]
    public void PartialNames_DoNotCloseOtherAppsProcesses()
    {
        // "edge" must not close msedgewebview2, which other apps use for their windows.
        var plan = CloseAppPlanner.Plan("edge", new[] { P(1, "msedgewebview2") });
        Assert.Equal(CloseOutcome.NotRunning, plan.Outcome);
    }

    [Fact]
    public void TaskManager_AliasesToTaskmgr()
    {
        var plan = CloseAppPlanner.Plan("task manager", new[] { P(9, "Taskmgr") });
        Assert.Equal(CloseOutcome.Close, plan.Outcome);
    }

    [Fact]
    public void AProtectedProcessAmongMatches_IsSkipped()
    {
        var plan = CloseAppPlanner.Plan("explorer", new[] { P(4, "explorer") });
        Assert.Equal(CloseOutcome.Protected, plan.Outcome);
    }

    [Fact]
    public void Describe_ListsInspectedProcessesAndMatch_WithoutQuotes()
    {
        var running = new[] { P(1, "chrome"), P(2, "notepad"), P(3, "spotify", window: false) };
        var plan = CloseAppPlanner.Plan("chrome", running);
        var line = CloseAppPlanner.Describe("chrome", running, plan);
        Assert.Contains("inspected 3 processes", line);
        Assert.Contains("chrome pid 1 (window)", line);
        Assert.Contains("Windows open: chrome, notepad", line);
        Assert.DoesNotContain("\"", line);
    }
}
