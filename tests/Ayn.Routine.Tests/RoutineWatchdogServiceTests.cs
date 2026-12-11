using Ayn.Routine;
using Xunit;

namespace Ayn.Routine.Tests;

public sealed class RoutineWatchdogServiceTests
{
    private static readonly DateTime Start = new(2026, 11, 29, 8, 0, 0, DateTimeKind.Local);

    private static WatchdogInputs Input(DateTime now, bool youtube = false, bool active = true,
        IReadOnlyList<PrayerMoment>? prayers = null, IReadOnlyList<RoutineSchedule>? schedules = null,
        bool onBreak = false)
        => new(now, youtube, active, prayers, schedules, onBreak);

    private static RoutineWatchdogService New(RoutineWatchdogConfig? config = null)
    {
        var s = new RoutineWatchdogService(config);
        s.Tick(Input(Start)); // prime the clock at t0
        return s;
    }

    private static IReadOnlyList<RoutineAlert> Advance(RoutineWatchdogService s, int minutes,
        bool youtube = false, bool active = true, DateTime? from = null,
        IReadOnlyList<PrayerMoment>? prayers = null, IReadOnlyList<RoutineSchedule>? schedules = null,
        bool onBreak = false)
    {
        var now = from ?? Start;
        var all = new List<RoutineAlert>();
        for (var i = 1; i <= minutes; i++)
            all.AddRange(s.Tick(Input(now.AddMinutes(i), youtube, active, prayers, schedules, onBreak)));
        return all;
    }

    [Fact]
    public void ManualBreak_SuppressesStandUp_AndTheSittingCountRestartsAfterIt()
    {
        var s = New();
        // 60 min of sitting, then a 30 min break the user started from the Stretch & Break card.
        var before = Advance(s, 60);
        Assert.DoesNotContain(before, a => a.Kind == RoutineAlertKind.StandUp);

        var during = Advance(s, 30, from: Start.AddMinutes(60), onBreak: true);
        Assert.DoesNotContain(during, a => a.Kind == RoutineAlertKind.StandUp);
        Assert.False(s.Snapshot.StandUpDue);
        Assert.Equal(TimeSpan.Zero, s.Snapshot.ActiveSitting);

        // Right after the break, the 75 minute goal starts again from zero: no alert at 74 min, alert at 75.
        var afterShort = Advance(s, 74, from: Start.AddMinutes(90));
        Assert.DoesNotContain(afterShort, a => a.Kind == RoutineAlertKind.StandUp);
        var afterGoal = Advance(s, 1, from: Start.AddMinutes(164));
        Assert.Contains(afterGoal, a => a.Kind == RoutineAlertKind.StandUp);
    }

    [Fact]
    public void YouTube_WarnsAt30_45_And60Minutes_AndRepeatsEvery15()
    {
        var s = New();
        var alerts = Advance(s, 75, youtube: true, active: false);
        var kinds = alerts.Select(a => a.Kind).ToList();

        Assert.Single(kinds, k => k == RoutineAlertKind.YouTubeWarning);
        Assert.Contains(RoutineAlertKind.YouTubeBreakPrompt, kinds);
        Assert.Equal(2, kinds.Count(k => k == RoutineAlertKind.YouTubePersistent));
        Assert.Equal(TimeSpan.FromMinutes(75), s.Snapshot.ContinuousYouTube);
    }

    [Fact]
    public void YouTube_DoesNotResetUntilFiveContinuousMinutesAway()
    {
        var s = New();
        Advance(s, 20, youtube: true);
        Advance(s, 4, youtube: false, from: Start.AddMinutes(20));
        Assert.Equal(TimeSpan.FromMinutes(20), s.Snapshot.ContinuousYouTube);

        Advance(s, 1, youtube: false, from: Start.AddMinutes(24));
        Assert.Equal(TimeSpan.Zero, s.Snapshot.ContinuousYouTube);
    }

    [Fact]
    public void Sitting_FiresStandUpAtGoal_AndCreditsBreakAfterTenIdleMinutes()
    {
        var cfg = new RoutineWatchdogConfig { SittingGoalMinutes = 75 };
        var s = New(cfg);
        var alerts = Advance(s, 76, active: true);
        Assert.Contains(alerts, a => a.Kind == RoutineAlertKind.StandUp && a.Sticky);
        Assert.True(s.Snapshot.StandUpDue);

        Advance(s, 10, active: false, from: Start.AddMinutes(76));
        Assert.False(s.Snapshot.StandUpDue);
        Assert.Equal(TimeSpan.Zero, s.Snapshot.ActiveSitting);
    }

    [Fact]
    public void Sitting_StandUpCountdownExpiresAfterTenMinutes_AndSnoozeIsLimitedToOne()
    {
        var cfg = new RoutineWatchdogConfig { SittingGoalMinutes = 10, BreakLengthMinutes = 10 };
        var s = New(cfg);
        Advance(s, 11, active: true);

        var countdown = Advance(s, 5, active: true, from: Start.AddMinutes(11));
        Assert.Contains(countdown, a => a.Kind == RoutineAlertKind.StandUpCountdown);
        Assert.True(s.Snapshot.StandUpRemaining.HasValue);
        Assert.InRange(s.Snapshot.StandUpRemaining!.Value, TimeSpan.Zero, TimeSpan.FromMinutes(10));

        s.SnoozeStandUp();
        var afterSnooze = Advance(s, 11, active: true, from: Start.AddMinutes(16));
        Assert.DoesNotContain(afterSnooze, a => a.Kind == RoutineAlertKind.StandUp);
        Assert.Equal(1, s.Snapshot.StandUpSnoozes);

        var next = Advance(s, 11, active: true, from: Start.AddMinutes(27));
        Assert.Contains(next, a => a.Kind == RoutineAlertKind.StandUp);
    }

    [Fact]
    public void Water_RemindsEveryFiftyActiveMinutes_AndIsSuppressedWhileFasting()
    {
        var cfg = new RoutineWatchdogConfig { WaterIntervalMinutes = 50 };
        var s = New(cfg);
        Assert.Contains(Advance(s, 51), a => a.Kind == RoutineAlertKind.Water);

        s.SetFasting(true);
        Assert.DoesNotContain(Advance(s, 51, from: Start.AddMinutes(51)), a => a.Kind == RoutineAlertKind.Water);

        s.SetFasting(false);
        s.AddWaterGlass();
        Assert.Equal(1, s.Snapshot.WaterGlasses);
    }

    [Fact]
    public void Salat_FiresTenMinuteHeadsUpThenExactAzan_OncePerDay()
    {
        var s = New();
        var zuhr = Start.AddMinutes(35);
        var prayers = new[] { new PrayerMoment("Zuhr", zuhr) };

        var before = Advance(s, 26, prayers: prayers);
        Assert.Contains(before, a => a.Kind == RoutineAlertKind.PrayerHeadsUp && a.Priority == RoutinePriority.Salat);
        Assert.DoesNotContain(before, a => a.Kind == RoutineAlertKind.PrayerAzan);

        var at = Advance(s, 10, prayers: prayers, from: Start.AddMinutes(26));
        Assert.Contains(at, a => a.Kind == RoutineAlertKind.PrayerAzan);
        Assert.DoesNotContain(Advance(s, 5, prayers: prayers, from: Start.AddMinutes(36)),
            a => a.Kind == RoutineAlertKind.PrayerAzan);
    }

    [Fact]
    public void Jumuah_WarnsThirtyMinutesAhead_AndNamesTheFridayPrayer()
    {
        var s = New();
        var prayers = new[] { new PrayerMoment("Dhuhr", Start.AddMinutes(45), IsJumuah: true) };

        Assert.DoesNotContain(Advance(s, 14, prayers: prayers), a => a.Kind == RoutineAlertKind.PrayerHeadsUp);
        var headsUp = Advance(s, 1, prayers: prayers, from: Start.AddMinutes(14))
            .Single(a => a.Kind == RoutineAlertKind.PrayerHeadsUp);
        Assert.Equal("Jumu'ah in 30 minutes", headsUp.Title);

        var later = Advance(s, 30, prayers: prayers, from: Start.AddMinutes(15));
        Assert.DoesNotContain(later, a => a.Kind == RoutineAlertKind.PrayerHeadsUp);
        var azan = later.Single(a => a.Kind == RoutineAlertKind.PrayerAzan);
        Assert.StartsWith("Jumu'ah", azan.Title);
        // The key stays the same as the other salat reminder's, so the two replace each other instead of stacking.
        Assert.Equal("salat-Dhuhr", azan.Key);
    }

    [Fact]
    public void FoodAndGym_UseFixedTimesAndPrayerRelativeOffsets()
    {
        var cfg = new RoutineWatchdogConfig
        {
            Breakfast = new RoutineSchedule("breakfast", "Breakfast", new TimeOnly(8, 30), null, 0, 0),
            Gym = new RoutineSchedule("gym", "Gym / Walk", null, "Asr", 20, 30)
        };
        var s = New(cfg);
        var asr = Start.AddMinutes(40);

        var alerts = Advance(s, 70, prayers: new[] { new PrayerMoment("Asr", asr) }, schedules: cfg.AllSchedules);
        Assert.Contains(alerts, a => a.Key == "breakfast" && a.Kind == RoutineAlertKind.Food);
        Assert.Contains(alerts, a => a.Key == "gym-prep" && a.Kind == RoutineAlertKind.GymPrep);
        Assert.Contains(alerts, a => a.Key == "gym" && a.Kind == RoutineAlertKind.GymGo && a.WalkingAnimation);
    }

    [Fact]
    public void PriorityDispatcher_NeverLetsLowPriorityToastReplaceStickyPrayerCard()
    {
        var s = New();
        var maghrib = Start.AddMinutes(1);
        var alerts = Advance(s, 2, youtube: true, prayers: new[] { new PrayerMoment("Maghrib", maghrib) });
        var azan = alerts.Single(a => a.Kind == RoutineAlertKind.PrayerAzan);
        Assert.True(azan.Sticky);
        Assert.Equal(RoutinePriority.Salat, alerts.Max(a => a.Priority));
        Assert.Equal("salat-Maghrib", s.Snapshot.StickyKey);
    }

    [Fact]
    public void ClockJumpForward_DoesNotInflateCounters()
    {
        var s = New();
        s.Tick(Input(Start));
        var alerts = s.Tick(Input(Start.AddDays(1)));
        Assert.DoesNotContain(alerts, a => a.Kind == RoutineAlertKind.StandUp);
        Assert.Equal(TimeSpan.Zero, s.Snapshot.ActiveSitting);
    }
}
