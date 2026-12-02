using System;
using System.IO;
using WindowsBuddy.Services;
using Xunit;

namespace Ayn.Tests;

public class PowerUsageTests
{
    private sealed class Clock
    {
        public DateTime Now = new(2026, 12, 2, 9, 0, 0);
    }

    private static (PowerUsageStore store, Clock clock, string path) Make()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ayn-power-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "power-usage.json");
        var clock = new Clock();
        return (new PowerUsageStore(path, () => clock.Now), clock, path);
    }

    [Fact]
    public void Kwh_IsWattsTimesHoursOverAThousand()
    {
        Assert.Equal(0.12, PowerMath.Kwh(120, TimeSpan.FromHours(1)), 6);
        Assert.Equal(0.24, PowerMath.Kwh(120, TimeSpan.FromHours(2)), 6);
        Assert.Equal(0.0, PowerMath.Kwh(120, TimeSpan.Zero), 6);
    }

    [Fact]
    public void Cost_IsKwhTimesUnitPrice()
    {
        Assert.Equal(0.36, PowerMath.Cost(0.12, 3.0), 6);
        Assert.Equal(0.0, PowerMath.Cost(0.12, 0), 6);
    }

    [Fact]
    public void DefaultSettings_Are120WattsAndFreePrice()
    {
        var d = PowerSettings.Default;
        Assert.Equal(120, d.AverageWatts);
        Assert.Equal(0, d.PricePerKwh);
    }

    [Theory]
    [InlineData(5, 10)]
    [InlineData(10, 10)]
    [InlineData(2000, 2000)]
    [InlineData(9000, 2000)]
    public void Watts_AreClampedToTenThroughTwoThousand(double requested, double expected)
    {
        Assert.Equal(expected, PowerSettings.Clamped(requested, 1).AverageWatts);
    }

    [Fact]
    public void NegativePrice_IsRaisedToZero_AndNaNFallsBack()
    {
        Assert.Equal(0, PowerSettings.Clamped(120, -4).PricePerKwh);
        Assert.Equal(120, PowerSettings.Clamped(double.NaN, 2).AverageWatts);
    }

    [Fact]
    public void AcTime_AddsToTodayAndSession()
    {
        var (store, clock, _) = Make();
        store.AddAcTime(TimeSpan.FromMinutes(30), onAcPower: true);
        store.AddAcTime(TimeSpan.FromMinutes(30), onAcPower: true);
        Assert.Equal(TimeSpan.FromHours(1), store.OnAcOn(clock.Now));
        Assert.Equal(TimeSpan.FromHours(1), store.Session);
    }

    [Fact]
    public void BatteryTime_IsNotCounted()
    {
        var (store, clock, _) = Make();
        store.AddAcTime(TimeSpan.FromHours(3), onAcPower: false);
        Assert.Equal(TimeSpan.Zero, store.OnAcOn(clock.Now));
        Assert.Equal(TimeSpan.Zero, store.Session);
    }

    [Fact]
    public void Estimate_UsesTheSavedWattsAndPrice()
    {
        var (store, _, _) = Make();
        store.Settings = new PowerSettings(200, 5);
        var (kwh, cost) = store.Estimate(TimeSpan.FromHours(2));
        Assert.Equal(0.4, kwh, 6);
        Assert.Equal(2.0, cost, 6);
    }

    [Fact]
    public void SettingsAndDays_SurviveARestart()
    {
        var (store, clock, path) = Make();
        store.Settings = new PowerSettings(150, 4.5);
        store.AddAcTime(TimeSpan.FromMinutes(90), onAcPower: true);

        var reopened = new PowerUsageStore(path, () => clock.Now);
        Assert.Equal(150, reopened.Settings.AverageWatts);
        Assert.Equal(4.5, reopened.Settings.PricePerKwh);
        Assert.Equal(TimeSpan.FromMinutes(90), reopened.OnAcOn(clock.Now));
    }

    [Fact]
    public void NewDay_StartsAtZero_ButYesterdayIsKept()
    {
        var (store, clock, _) = Make();
        store.AddAcTime(TimeSpan.FromHours(2), onAcPower: true);
        clock.Now = clock.Now.AddDays(1);
        Assert.Equal(TimeSpan.Zero, store.OnAcOn(clock.Now));
        Assert.Equal(TimeSpan.FromHours(2), store.OnAcOn(clock.Now.AddDays(-1)));
    }

    [Fact]
    public void CorruptFile_StartsFresh()
    {
        var (_, clock, path) = Make();
        File.WriteAllText(path, "{ broken");
        var fresh = new PowerUsageStore(path, () => clock.Now);
        Assert.Equal(PowerSettings.Default, fresh.Settings);
        Assert.Equal(TimeSpan.Zero, fresh.OnAcOn(clock.Now));
    }
}
