using System;
using System.IO;
using WindowsBuddy.Tools.Timer;
using Xunit;

namespace Ayn.Tests;

public class Step2HydrationTests
{
    private sealed class Clock
    {
        public DateTime Now = new(2026, 12, 2, 9, 0, 0);
    }

    private static (HydrationService service, Clock clock, string path) Make()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ayn-hyd-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "hydration.json");
        var clock = new Clock();
        return (new HydrationService(path, () => clock.Now), clock, path);
    }

    [Fact]
    public void Target_DefaultsToTwoAndAHalfLitres()
    {
        var (service, _, _) = Make();
        Assert.Equal(2500, service.TargetMl);
    }

    [Fact]
    public void Add_AccumulatesToday()
    {
        var (service, _, _) = Make();
        service.Add(250);
        service.Add(500);
        Assert.Equal(750, service.TodayMl);
    }

    [Fact]
    public void Remove_IsClampedAtZero()
    {
        var (service, _, _) = Make();
        service.Add(250);
        Assert.Equal(0, service.Remove(500));
        Assert.Equal(0, service.TodayMl);
    }

    [Fact]
    public void Remove_UndoesAGlass()
    {
        var (service, _, _) = Make();
        service.Add(500);
        service.Remove(250);
        Assert.Equal(250, service.TodayMl);
    }

    [Fact]
    public void NewDay_StartsAtZeroAndKeepsYesterday()
    {
        var (service, clock, _) = Make();
        service.Add(750);
        clock.Now = clock.Now.AddDays(1);
        Assert.Equal(0, service.TodayMl);
        Assert.Equal(750, service.Get(clock.Now.AddDays(-1).Date));
    }

    [Fact]
    public void Totals_SurviveARestart()
    {
        var (service, clock, path) = Make();
        service.Add(1000);
        service.TargetMl = 3000;
        var reloaded = new HydrationService(path, () => clock.Now);
        Assert.Equal(1000, reloaded.TodayMl);
        Assert.Equal(3000, reloaded.TargetMl);
    }

    [Fact]
    public void Target_NeverDropsBelowOneGlass()
    {
        var (service, _, _) = Make();
        service.TargetMl = 10;
        Assert.Equal(HydrationService.GlassMl, service.TargetMl);
    }

    [Fact]
    public void Progress_IsCappedAtOne()
    {
        var (service, _, _) = Make();
        service.TargetMl = 500;
        service.Add(1000);
        Assert.Equal(1.0, service.Progress);
    }

    [Fact]
    public void OldDays_AreDroppedAfterSixtyDays()
    {
        var (service, clock, path) = Make();
        service.Add(100);
        clock.Now = clock.Now.AddDays(70);
        service.Add(50);
        var text = File.ReadAllText(path);
        Assert.DoesNotContain("2026-12-02", text);
        Assert.Equal(50, service.TodayMl);
    }

    [Fact]
    public void CorruptFile_StartsFreshWithoutThrowing()
    {
        var (service, _, path) = Make();
        File.WriteAllText(path, "not json");
        var fresh = new HydrationService(path, () => new DateTime(2026, 12, 2));
        Assert.Equal(0, fresh.TodayMl);
        Assert.Equal(2500, fresh.TargetMl);
    }
}
