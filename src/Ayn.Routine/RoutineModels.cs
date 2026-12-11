using System.Globalization;

namespace Ayn.Routine;

/// <summary>Alert severities. Higher values win the notch priority dispatcher.</summary>
public static class RoutinePriority
{
    public const int Info = 10;
    public const int Water = 30;
    public const int Meal = 30;
    public const int YouTube = 35;
    public const int Break = 40;
    public const int StandUp = 45;
    public const int Salat = 50;
}

public enum RoutineAlertKind
{
    YouTubeWarning,
    YouTubeBreakPrompt,
    YouTubePersistent,
    StandUp,
    StandUpCountdown,
    Water,
    PrayerHeadsUp,
    PrayerAzan,
    Food,
    GymPrep,
    GymGo
}

public sealed record RoutineAlert(
    RoutineAlertKind Kind,
    string Key,
    string Title,
    string Message,
    int Priority,
    bool Sticky = false,
    TimeSpan? Countdown = null,
    bool WalkingAnimation = false,
    bool Dismissible = true);

public sealed record PrayerMoment(string Name, DateTime Time, bool IsJumuah = false)
{
    /// <summary>The name for alerts. <see cref="Name"/> stays the stable key.</summary>
    public string DisplayName => IsJumuah ? "Jumu'ah" : Name;
}

/// <summary>
/// A routine item. Either <see cref="FixedTime"/> is set, or it is anchored to a
/// prayer (<see cref="AnchorPrayer"/>) with <see cref="OffsetMinutes"/>.
/// </summary>
public sealed record RoutineSchedule(
    string Key,
    string Title,
    TimeOnly? FixedTime,
    string? AnchorPrayer,
    int OffsetMinutes,
    int PrepMinutes)
{
    public bool WalkingAnimation => Key.Equals("gym", StringComparison.OrdinalIgnoreCase);
}

public sealed record WatchdogInputs(
    DateTime Now,
    bool YouTubeActive,
    bool UserActive,
    IReadOnlyList<PrayerMoment>? Prayers = null,
    IReadOnlyList<RoutineSchedule>? Schedules = null,
    bool OnManualBreak = false);

public sealed record RoutineWatchdogSnapshot(
    TimeSpan ContinuousYouTube,
    TimeSpan AwayFromYouTube,
    TimeSpan ActiveSitting,
    TimeSpan ContinuousIdle,
    int WaterGlasses,
    bool Fasting,
    bool StandUpDue,
    TimeSpan? StandUpRemaining,
    bool StandUpSnoozed,
    int StandUpSnoozes,
    string? StickyKey);

public sealed class RoutineWatchdogConfig
{
    public int YouTubeAwayResetMinutes { get; set; } = 5;
    public int YouTubeWarnMinutes { get; set; } = 30;
    public int YouTubeBreakPromptMinutes { get; set; } = 45;
    public int YouTubePersistentMinutes { get; set; } = 60;
    public int YouTubeRepeatMinutes { get; set; } = 15;

    public int IdleThresholdMinutes { get; set; } = 3;
    public int SittingGoalMinutes { get; set; } = 75;
    public int BreakCreditMinutes { get; set; } = 10;
    public int BreakLengthMinutes { get; set; } = 10;

    public int WaterIntervalMinutes { get; set; } = 50;
    public bool FastingMode { get; set; }
    public int PrayerHeadsUpMinutes { get; set; } = 10;
    /// <summary>Longer than the daily warning: it leaves time for ghusl, the trip to the mosque and the khutbah.</summary>
    public int JumuahHeadsUpMinutes { get; set; } = 30;
    public bool AutoPauseMediaOnAzan { get; set; } = true;

    public RoutineSchedule Breakfast { get; set; } = new(
        "breakfast", "Breakfast", new TimeOnly(8, 30), null, 0, 0);
    public RoutineSchedule Lunch { get; set; } = new(
        "lunch", "Lunch", null, "Zuhr", 25, 0);
    public RoutineSchedule Gym { get; set; } = new(
        "gym", "Gym / Walk", null, "Asr", 20, 30);
    public RoutineSchedule Dinner { get; set; } = new(
        "dinner", "Dinner", null, "Isha", 15, 0);

    public IReadOnlyList<RoutineSchedule> AllSchedules => new[]
    {
        Breakfast, Lunch, Gym, Dinner
    }.Where(s => s is not null).ToArray();

    public void Sanitize()
    {
        YouTubeAwayResetMinutes = Clamp(YouTubeAwayResetMinutes, 1, 60);
        YouTubeWarnMinutes = Clamp(YouTubeWarnMinutes, 1, 480);
        YouTubeBreakPromptMinutes = Clamp(YouTubeBreakPromptMinutes, YouTubeWarnMinutes + 1, 600);
        YouTubePersistentMinutes = Clamp(YouTubePersistentMinutes, YouTubeBreakPromptMinutes + 1, 720);
        YouTubeRepeatMinutes = Clamp(YouTubeRepeatMinutes, 1, 120);
        IdleThresholdMinutes = Clamp(IdleThresholdMinutes, 1, 30);
        SittingGoalMinutes = Clamp(SittingGoalMinutes, 60, 90);
        BreakCreditMinutes = Clamp(BreakCreditMinutes, 1, 60);
        BreakLengthMinutes = Clamp(BreakLengthMinutes, 1, 60);
        WaterIntervalMinutes = Clamp(WaterIntervalMinutes, 5, 240);
        PrayerHeadsUpMinutes = Clamp(PrayerHeadsUpMinutes, 0, 60);
        JumuahHeadsUpMinutes = Clamp(JumuahHeadsUpMinutes, 0, 120);
    }

    private static int Clamp(int value, int min, int max) => Math.Min(max, Math.Max(min, value));
}

internal static class Key
{
    public static string Date(DateTime now) => now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
