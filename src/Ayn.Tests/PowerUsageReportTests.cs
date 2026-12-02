using System;
using System.IO;
using WindowsBuddy.Services;
using Xunit;

namespace Ayn.Tests;

/// <summary>The card's numbers: today, the earlier days of the month, the month total, and the cost on that total.</summary>
public class PowerUsageReportTests
{
    private static PowerUsageStore Make(out DateTime[] clock)
    {
        var path = Path.Combine(Path.GetTempPath(), "ayn-report-" + Guid.NewGuid().ToString("N"), "power-usage.json");
        clock = new[] { new DateTime(2026, 12, 10, 9, 0, 0) };
        var c = clock;
        return new PowerUsageStore(path, () => c[0]);
    }

    [Fact]
    public void OnThe10th_ShowsNineEarlierDaysPlusToday()
    {
        var store = Make(out var clock);
        store.Settings = new PowerSettings(100, 0);
        clock[0] = new DateTime(2026, 12, 3, 9, 0, 0); store.AddAcTime(TimeSpan.FromHours(10), true); // 1.0 kWh
        clock[0] = new DateTime(2026, 12, 9, 9, 0, 0); store.AddAcTime(TimeSpan.FromHours(20), true); // 2.0 kWh
        clock[0] = new DateTime(2026, 12, 10, 9, 0, 0); store.AddAcTime(TimeSpan.FromHours(5), true);  // 0.5 kWh today

        var report = store.Report(new DateTime(2026, 12, 10, 9, 0, 0));
        Assert.Equal(0.5, report.TodayKwh, 6);
        Assert.Equal(3.0, report.PreviousKwh, 6);
        Assert.Equal(3.5, report.MonthKwh, 6);
    }

    [Fact]
    public void Cost_IsTheMonthTotalTimesTheUnitPrice()
    {
        var store = Make(out var clock);
        store.Settings = new PowerSettings(100, 8.5);
        clock[0] = new DateTime(2026, 12, 2, 9, 0, 0); store.AddAcTime(TimeSpan.FromHours(10), true); // 1 kWh
        clock[0] = new DateTime(2026, 12, 10, 9, 0, 0); store.AddAcTime(TimeSpan.FromHours(10), true); // 1 kWh

        var report = store.Report(clock[0]);
        Assert.True(report.HasPrice);
        Assert.Equal(2.0, report.MonthKwh, 6);
        Assert.Equal(17.0, report.Cost, 6);
    }

    [Fact]
    public void NoUnitPrice_ShowsUsageButNoCost()
    {
        var store = Make(out var clock);
        store.Settings = new PowerSettings(100, 0);
        store.AddAcTime(TimeSpan.FromHours(1), true);
        var report = store.Report(clock[0]);
        Assert.False(report.HasPrice);
        Assert.Equal(0, report.Cost);
        Assert.Equal(0.1, report.MonthKwh, 6);
    }

    [Fact]
    public void NewMonth_StartsTheMonthTotalAtZero()
    {
        var store = Make(out var clock);
        store.Settings = new PowerSettings(100, 0);
        clock[0] = new DateTime(2026, 11, 28, 9, 0, 0); store.AddAcTime(TimeSpan.FromHours(10), true);
        clock[0] = new DateTime(2026, 12, 1, 9, 0, 0);
        var report = store.Report(clock[0]);
        Assert.Equal(0, report.PreviousKwh, 6);
        Assert.Equal(0, report.MonthKwh, 6);
    }

    [Fact]
    public void BatteryTime_IsNotCountedInTheReport()
    {
        var store = Make(out var clock);
        store.Settings = new PowerSettings(100, 0);
        store.AddAcTime(TimeSpan.FromHours(4), onAcPower: false);
        Assert.Equal(0, store.Report(clock[0]).MonthKwh, 6);
    }

    [Fact]
    public void UnitPrice_SurvivesARestart()
    {
        var path = Path.Combine(Path.GetTempPath(), "ayn-report-" + Guid.NewGuid().ToString("N"), "power-usage.json");
        var now = new DateTime(2026, 12, 2, 9, 0, 0);
        new PowerUsageStore(path, () => now).Settings = new PowerSettings(150, 7.25);
        Assert.Equal(7.25, new PowerUsageStore(path, () => now).Settings.PricePerKwh, 6);
    }
}
