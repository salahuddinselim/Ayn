using System;
using System.IO;
using System.Linq;
using WindowsBuddy.Extras;
using WindowsBuddy.Extras.AiModels;
using WindowsBuddy.Tools.Timer;
using Xunit;

namespace Ayn.Tests;

/// <summary>On Fridays Dhuhr is shown as Jumu'ah, optionally at the mosque's own time. The stored name stays "Dhuhr".</summary>
public class JumuahTests
{
    private static readonly DateTime Friday = new(2026, 12, 11);
    private static readonly DateTime Thursday = new(2026, 12, 10);

    private static AynPrayerTime[] Day(DateTime date) => new[]
    {
        new AynPrayerTime("Fajr", date.AddHours(5)),
        new AynPrayerTime("Sunrise", date.AddHours(6.5)),
        new AynPrayerTime("Dhuhr", date.AddHours(12)),
        new AynPrayerTime("Asr", date.AddHours(15.5)),
        new AynPrayerTime("Maghrib", date.AddHours(17)),
        new AynPrayerTime("Isha", date.AddHours(18.5)),
    };

    private static DateTime DhuhrTime(System.Collections.Generic.IEnumerable<AynPrayerTime> prayers) =>
        prayers.Single(p => p.Name == "Dhuhr").Time;

    private static SalatLogService Log(string path = null) =>
        new(path ?? Path.Combine(Path.GetTempPath(), "ayn-jumuah-test-" + Guid.NewGuid().ToString("N"), "salat-log.json"), () => Friday);

    [Fact]
    public void OnlyDhuhrIsRenamed_OnFriday()
    {
        Assert.Equal(new[] { "Fajr", "Sunrise", "Jumu'ah", "Asr", "Maghrib", "Isha" }, Day(Friday).Select(p => p.DisplayName));
    }

    [Fact]
    public void DhuhrKeepsItsName_OnTheOtherSixDays()
    {
        for (int i = 1; i <= 6; i++) Assert.Equal("Dhuhr", AynSalatService.DisplayName("Dhuhr", Friday.AddDays(i)));
    }

    [Fact]
    public void MosqueTime_ReplacesOnlyTheFridayDhuhrTime()
    {
        var times = AynSalatService.WithJumuahTime(Day(Friday), "13:30");
        Assert.Equal(Friday.AddHours(13.5), DhuhrTime(times));
        Assert.Equal(Day(Friday).Where(p => p.Name != "Dhuhr"), times.Where(p => p.Name != "Dhuhr"));
    }

    [Fact]
    public void MosqueTime_IsIgnoredOnOtherDays()
    {
        Assert.Equal(Thursday.AddHours(12), DhuhrTime(AynSalatService.WithJumuahTime(Day(Thursday), "13:30")));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("half one")]
    [InlineData("01:30")] // before Dhuhr begins: 1:30 typed without the 24-hour clock
    [InlineData("15:30")] // Asr has begun
    public void MosqueTime_FallsBackToTheCalculatedTime(string setting)
    {
        Assert.Equal(Friday.AddHours(12), DhuhrTime(AynSalatService.WithJumuahTime(Day(Friday), setting)));
    }

    [Theory]
    [InlineData("9:05", "09:05")]
    [InlineData(" 13:30 ", "13:30")]
    [InlineData("25:00", "")]
    [InlineData(null, "")]
    public void Config_KeepsOnlyAValidMosqueTime(string saved, string expected)
    {
        var config = new AynExtrasConfig { JumuahTime = saved };
        config.Sanitize();
        Assert.Equal(expected, config.JumuahTime);
    }

    [Fact]
    public void AssistantReply_SaysJumuahOnFriday()
    {
        Assert.Equal("Next Salat: Jumu'ah at 12:00 PM", AssistantTools.NextSalat(Day(Friday), Friday.AddHours(10)));
    }

    [Fact]
    public void ReminderText_MentionsTheMosqueOnlyForJumuah()
    {
        Assert.Equal(("Jumu'ah time", "It is time for Jumu'ah. Head to the mosque."),
            AynSalatService.ReminderText(new AynPrayerTime("Dhuhr", Friday.AddHours(12))));
        Assert.Equal(("Dhuhr time", "Dhuhr has begun. It is a good time to pause and pray."),
            AynSalatService.ReminderText(new AynPrayerTime("Dhuhr", Thursday.AddHours(12))));
    }

    [Fact]
    public void MissedLines_NameTheFridayPrayerJumuah()
    {
        var log = Log();
        log.SetStatus(Friday, "Dhuhr", PrayerStatus.Missed);
        log.SetStatus(Thursday, "Dhuhr", PrayerStatus.Missed);
        Assert.Equal(new[] { "Dec 11: Jumu'ah missed", "Dec 10: Dhuhr missed" }, log.MissedLines(30));
    }

    [Fact]
    public void ExistingLog_StillCountsItsFridayDhuhr()
    {
        var path = Path.Combine(Path.GetTempPath(), "ayn-jumuah-test-" + Guid.NewGuid().ToString("N"), "salat-log.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, "{\"Days\":{\"2026-12-11\":{\"Fajr\":\"Completed\",\"Dhuhr\":\"Completed\",\"Asr\":\"Completed\",\"Maghrib\":\"Completed\",\"Isha\":\"Completed\"}}}");
        Assert.True(Log(path).IsDayComplete(Friday));
        Assert.Equal(1, Log(path).CurrentStreak());
    }

    [Fact]
    public void Reminders_SkipSunrise()
    {
        Assert.Equal(SalatLogService.Prayers, AynSalatService.PrayersToRemind(true, Day(Thursday)).Select(p => p.Name));
    }

    [Fact]
    public void Reminders_AreSilentWhenPrayerNotificationsAreOff()
    {
        Assert.Empty(AynSalatService.PrayersToRemind(false, Day(Friday)));
    }

    [Fact]
    public void Watchdog_GetsNoPrayersWhenNotificationsAreOff()
    {
        Assert.Empty(RoutineWatchdogHost.PrayerMoments(false, Day(Friday)));
    }

    [Fact]
    public void Watchdog_GetsTheFivePrayers_WithFridayDhuhrMarkedJumuah()
    {
        var moments = RoutineWatchdogHost.PrayerMoments(true, Day(Friday));
        Assert.Equal(SalatLogService.Prayers, moments.Select(m => m.Name));
        Assert.Equal("Dhuhr", moments.Single(m => m.IsJumuah).Name);
    }

    [Fact]
    public void AssistantReply_NeverOffersSunriseAsTheNextPrayer()
    {
        Assert.Equal("Next Salat: Dhuhr at 12:00 PM", AssistantTools.NextSalat(Day(Thursday), Thursday.AddHours(6)));
    }
}
