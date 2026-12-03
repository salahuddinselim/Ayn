using System;
using System.IO;
using System.Linq;
using WindowsBuddy.Tools.Timer;
using Xunit;

namespace Ayn.Tests;

// Hydration and salat history must survive a restart, and a file the app cannot read must never be
// overwritten by the next save.
public sealed class PersistenceRoundTripTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ayn-persist-" + Guid.NewGuid().ToString("N"));

    public PersistenceRoundTripTests()
    {
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private static readonly DateTime Day = new DateTime(2026, 12, 3, 12, 0, 0);

    [Fact]
    public void Hydration_TotalsSurviveRestart()
    {
        string path = Path.Combine(_dir, "hydration.json");
        var first = new HydrationService(path, () => Day);
        first.Add(250);
        first.Add(500);

        var second = new HydrationService(path, () => Day);

        Assert.Equal(750, second.Get(Day));
    }

    [Fact]
    public void Salat_StatusSurvivesRestart()
    {
        string path = Path.Combine(_dir, "salat-log.json");
        var first = new SalatLogService(path, () => Day);
        first.SetStatus(Day, "Fajr", PrayerStatus.Completed);
        first.SetStatus(Day, "Asr", PrayerStatus.Missed);

        var second = new SalatLogService(path, () => Day);

        Assert.Equal(PrayerStatus.Completed, second.GetStatus(Day, "Fajr"));
        Assert.Equal(PrayerStatus.Missed, second.GetStatus(Day, "Asr"));
    }

    [Fact]
    public void Hydration_UnreadableFileIsKeptNotOverwritten()
    {
        string path = Path.Combine(_dir, "hydration.json");
        const string damaged = "… not json at all";
        File.WriteAllText(path, damaged);

        var service = new HydrationService(path, () => Day);
        service.Add(300);

        string[] kept = Directory.GetFiles(_dir, "hydration.unreadable-*.json");
        Assert.Single(kept);
        Assert.Equal(damaged, File.ReadAllText(kept[0]));
        Assert.Equal(300, new HydrationService(path, () => Day).Get(Day));
    }

    [Fact]
    public void Salat_UnreadableFileIsKeptNotOverwritten()
    {
        string path = Path.Combine(_dir, "salat-log.json");
        const string damaged = "…{";
        File.WriteAllText(path, damaged);

        var service = new SalatLogService(path, () => Day);
        service.SetStatus(Day, "Isha", PrayerStatus.Completed);

        string[] kept = Directory.GetFiles(_dir, "salat-log.unreadable-*.json");
        Assert.Single(kept);
        Assert.Equal(damaged, File.ReadAllText(kept[0]));
        Assert.Equal(PrayerStatus.Completed, new SalatLogService(path, () => Day).GetStatus(Day, "Isha"));
    }

    [Fact]
    public void Salat_PlainFileWithPlainJsonLoads()
    {
        string path = Path.Combine(_dir, "salat-log.json");
        File.WriteAllText(path, "{\n  \"Days\": {\n    \"2026-12-03\": { \"Dhuhr\": \"Completed\" }\n  }\n}");

        var service = new SalatLogService(path, () => Day);

        Assert.Equal(PrayerStatus.Completed, service.GetStatus(Day, "Dhuhr"));
        Assert.Empty(Directory.GetFiles(_dir, "*.unreadable-*"));
    }
}
