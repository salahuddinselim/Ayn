using System;
using System.IO;
using System.Linq;
using WindowsBuddy.Tools.Timer;
using Xunit;

namespace Ayn.Tests;

public class Step3SalatLogTests
{
    private sealed class Clock
    {
        public DateTime Now = new(2026, 12, 3, 9, 0, 0);
    }

    private static (SalatLogService log, Clock clock, string path) Make()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ayn-salat-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "salat-log.json");
        var clock = new Clock();
        return (new SalatLogService(path, () => clock.Now), clock, path);
    }

    private static void CompleteAll(SalatLogService log, DateTime day)
    {
        foreach (var p in SalatLogService.Prayers) log.SetStatus(day, p, PrayerStatus.Completed);
    }

    [Fact]
    public void EachPrayer_HasThreeStates()
    {
        var (log, clock, _) = Make();
        var today = clock.Now.Date;
        Assert.Equal(PrayerStatus.Pending, log.GetStatus(today, "Fajr"));
        log.SetStatus(today, "Fajr", PrayerStatus.Completed);
        Assert.Equal(PrayerStatus.Completed, log.GetStatus(today, "Fajr"));
        log.SetStatus(today, "Fajr", PrayerStatus.Missed);
        Assert.Equal(PrayerStatus.Missed, log.GetStatus(today, "Fajr"));
        log.SetStatus(today, "Fajr", PrayerStatus.Pending);
        Assert.Equal(PrayerStatus.Pending, log.GetStatus(today, "Fajr"));
    }

    [Fact]
    public void UnknownPrayerName_IsIgnored()
    {
        var (log, clock, _) = Make();
        log.SetStatus(clock.Now, "Lunch", PrayerStatus.Completed);
        Assert.Equal(0, log.CompletedCount(clock.Now.Date));
    }

    [Fact]
    public void RetroactiveMark_OnAPastDay_IsKept()
    {
        var (log, clock, _) = Make();
        var yesterday = clock.Now.Date.AddDays(-1);
        log.SetStatus(yesterday, "Asr", PrayerStatus.Completed);
        Assert.Equal(PrayerStatus.Completed, log.GetStatus(yesterday, "Asr"));
        Assert.Equal(PrayerStatus.Pending, log.GetStatus(clock.Now.Date, "Asr"));
    }

    [Fact]
    public void CompletedCount_CountsOnlyCompleted()
    {
        var (log, clock, _) = Make();
        log.SetStatus(clock.Now, "Fajr", PrayerStatus.Completed);
        log.SetStatus(clock.Now, "Dhuhr", PrayerStatus.Missed);
        Assert.Equal(1, log.CompletedCount(clock.Now.Date));
    }

    [Fact]
    public void Streak_CountsBackwardsFromToday_WhenTodayIsComplete()
    {
        var (log, clock, _) = Make();
        CompleteAll(log, clock.Now.Date);
        CompleteAll(log, clock.Now.Date.AddDays(-1));
        CompleteAll(log, clock.Now.Date.AddDays(-2));
        log.SetStatus(clock.Now.Date.AddDays(-3), "Isha", PrayerStatus.Completed);
        Assert.Equal(3, log.CurrentStreak());
    }

    [Fact]
    public void Streak_DoesNotBreakWhileTodayIsStillInProgress()
    {
        var (log, clock, _) = Make();
        CompleteAll(log, clock.Now.Date.AddDays(-1));
        CompleteAll(log, clock.Now.Date.AddDays(-2));
        log.SetStatus(clock.Now.Date, "Fajr", PrayerStatus.Completed);
        Assert.Equal(2, log.CurrentStreak());
    }

    [Fact]
    public void Streak_EndsAtAMissedDay()
    {
        var (log, clock, _) = Make();
        CompleteAll(log, clock.Now.Date);
        CompleteAll(log, clock.Now.Date.AddDays(-2));
        log.SetStatus(clock.Now.Date.AddDays(-1), "Maghrib", PrayerStatus.Missed);
        Assert.Equal(1, log.CurrentStreak());
    }

    [Fact]
    public void TotalCompletedDays_CountsAllFiveDays()
    {
        var (log, clock, _) = Make();
        CompleteAll(log, clock.Now.Date.AddDays(-10));
        CompleteAll(log, clock.Now.Date.AddDays(-4));
        log.SetStatus(clock.Now.Date.AddDays(-3), "Fajr", PrayerStatus.Completed);
        Assert.Equal(2, log.TotalCompletedDays());
    }

    [Fact]
    public void RecentMissed_ListsExactDateAndPrayer()
    {
        var (log, clock, _) = Make();
        log.SetStatus(new DateTime(2026, 12, 1), "Asr", PrayerStatus.Missed);
        log.SetStatus(new DateTime(2026, 12, 2), "Isha", PrayerStatus.Missed);
        var lines = log.MissedLines(30);
        Assert.Equal(new[] { "Dec 2: Isha missed", "Dec 1: Asr missed" }, lines);
    }

    [Fact]
    public void RecentMissed_RespectsTheWindow()
    {
        var (log, clock, _) = Make();
        log.SetStatus(clock.Now.Date.AddDays(-40), "Fajr", PrayerStatus.Missed);
        Assert.Empty(log.RecentMissed(30));
    }

    [Fact]
    public void Log_SurvivesARestart()
    {
        var (log, clock, path) = Make();
        log.SetStatus(clock.Now.Date, "Dhuhr", PrayerStatus.Completed);
        var reloaded = new SalatLogService(path, () => clock.Now);
        Assert.Equal(PrayerStatus.Completed, reloaded.GetStatus(clock.Now.Date, "Dhuhr"));
    }

    [Fact]
    public void CorruptFile_StartsFresh()
    {
        var (_, clock, path) = Make();
        File.WriteAllText(path, "{ broken");
        var fresh = new SalatLogService(path, () => clock.Now);
        Assert.Equal(0, fresh.CompletedCount(clock.Now.Date));
    }
}
