using System;
using System.Collections.Generic;
using WindowsBuddy.Services;
using Xunit;

namespace Ayn.Tests;

public class PcUptimeTests
{
    private static readonly DateOnly Day = new(2026, 11, 30);
    private static DateTime At(int h, int m = 0) => Day.ToDateTime(new TimeOnly(h, m));

    [Fact]
    public void BootToShutdown_CountsWholeSpan()
    {
        var events = new List<PowerEvent>
        {
            new(At(8), PowerEventKind.Boot),
            new(At(17), PowerEventKind.Shutdown),
        };
        var day = PcUptime.ForDay(events, Day, At(23));
        Assert.Equal(TimeSpan.FromHours(9), day.ScreenOn);
        Assert.Equal(At(8), day.FirstStart);
        Assert.Equal(At(17), day.LastEnd);
    }

    [Fact]
    public void SleepAndWake_ExcludeTheSleepGap()
    {
        var events = new List<PowerEvent>
        {
            new(At(8), PowerEventKind.Boot),
            new(At(12), PowerEventKind.Sleep),
            new(At(13), PowerEventKind.Wake),
            new(At(15), PowerEventKind.Shutdown),
        };
        var day = PcUptime.ForDay(events, Day, At(23));
        Assert.Equal(TimeSpan.FromHours(6), day.ScreenOn);
        Assert.Equal(TimeSpan.FromHours(7), day.ActiveSpan);
    }

    [Fact]
    public void OpenSession_CountsUpToNowOnly()
    {
        var events = new List<PowerEvent> { new(At(9), PowerEventKind.Boot) };
        var day = PcUptime.ForDay(events, Day, At(11, 30));
        Assert.Equal(TimeSpan.FromHours(2.5), day.ScreenOn);
    }

    [Fact]
    public void Session_CrossingMidnight_IsClippedToTheDay()
    {
        var events = new List<PowerEvent>
        {
            new(At(22), PowerEventKind.Boot),
            new(Day.AddDays(1).ToDateTime(new TimeOnly(2)), PowerEventKind.Shutdown),
        };
        var day = PcUptime.ForDay(events, Day, Day.AddDays(2).ToDateTime(TimeOnly.MinValue));
        Assert.Equal(TimeSpan.FromHours(2), day.ScreenOn);
    }

    [Fact]
    public void NoEvents_ReturnsZero()
    {
        var day = PcUptime.ForDay(new List<PowerEvent>(), Day, At(12));
        Assert.Equal(TimeSpan.Zero, day.ScreenOn);
        Assert.Null(day.FirstStart);
    }

    [Fact]
    public void Week_ReturnsSevenDaysOldestFirst()
    {
        var week = PcUptime.Week(new List<PowerEvent>(), Day, At(12));
        Assert.Equal(7, week.Count);
        Assert.Equal(Day.AddDays(-6), week[0].Day);
        Assert.Equal(Day, week[6].Day);
    }

    [Theory]
    [InlineData(6005, "", PowerEventKind.Boot)]
    [InlineData(6006, "", PowerEventKind.Shutdown)]
    [InlineData(6008, "", PowerEventKind.Shutdown)]
    [InlineData(1074, "", PowerEventKind.Shutdown)]
    [InlineData(42, "Microsoft-Windows-Kernel-Power", PowerEventKind.Sleep)]
    [InlineData(1, "Microsoft-Windows-Kernel-Power", PowerEventKind.Wake)]
    public void EventIds_MapToPowerKinds(int id, string provider, PowerEventKind expected)
    {
        Assert.Equal(expected, PcUptime.KindFor(id, provider));
    }

    [Fact]
    public void UnrelatedEvent_IsIgnored()
    {
        Assert.Null(PcUptime.KindFor(1, "SomeOtherProvider"));
        Assert.Null(PcUptime.KindFor(4624, "Microsoft-Windows-Security-Auditing"));
    }

    [Fact]
    public void Wake_FromPowerTroubleshooter_Counts()
    {
        Assert.Equal(WindowsBuddy.Services.PowerEventKind.Wake,
            WindowsBuddy.Services.PcUptime.KindFor(1, "Microsoft-Windows-Power-Troubleshooter"));
        Assert.Null(WindowsBuddy.Services.PcUptime.KindFor(1, "Microsoft-Windows-Kernel-General"));
    }}
