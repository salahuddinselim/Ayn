using System;
using System.IO;
using WindowsBuddy.Tools.Personal;
using WindowsBuddy.Tools.Timer;
using Xunit;

namespace Ayn.Tests;

public class Pass3SalatPanelTests
{
    private static SalatLogService Make(DateTime today)
    {
        var dir = Path.Combine(Path.GetTempPath(), "ayn-salat-panel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return new SalatLogService(Path.Combine(dir, "salat-log.json"), () => today);
    }

    private static void CompleteAll(SalatLogService log, DateTime day)
    {
        foreach (var p in SalatLogService.Prayers) log.SetStatus(day, p, PrayerStatus.Completed);
    }

    [Fact]
    public void Summary_ShowsStreakTotalsAndExactMisses()
    {
        var today = new DateTime(2026, 12, 3);
        var log = Make(today);
        CompleteAll(log, today);
        CompleteAll(log, today.AddDays(-1));
        log.SetStatus(new DateTime(2026, 12, 1), "Asr", PrayerStatus.Missed);

        var text = SalatTool.SummaryText(log, today);

        Assert.Contains("Current all-5 streak: 2 days", text);
        Assert.Contains("Total completed days: 2", text);
        Assert.Contains("Selected day: 5 / 5 completed today", text);
        Assert.Contains("Dec 1: Asr missed", text);
    }

    [Fact]
    public void Summary_ProgressFollowsTheSelectedDay()
    {
        var today = new DateTime(2026, 12, 3);
        var log = Make(today);
        var yesterday = today.AddDays(-1);
        log.SetStatus(yesterday, "Fajr", PrayerStatus.Completed);
        log.SetStatus(yesterday, "Dhuhr", PrayerStatus.Completed);

        var text = SalatTool.SummaryText(log, yesterday);

        Assert.Contains("Selected day: 2 / 5 completed", text);
        Assert.DoesNotContain("completed today", text);
    }

    [Fact]
    public void Summary_SaysNoMissesWhenThereAreNone()
    {
        var today = new DateTime(2026, 12, 3);
        var text = SalatTool.SummaryText(Make(today), today);
        Assert.Contains("No missed prayers in the last 30 days.", text);
    }

    [Fact]
    public void DateSelector_ReachesSixtyDaysBack()
    {
        Assert.Equal(60, SalatTool.MaxDaysBack);
    }
}
