using System;
using System.Collections.Generic;
using WindowsBuddy.Services;
using Xunit;

namespace Ayn.Tests;

/// <summary>Sequences taken from the real System event log that produced the wrong "PC on since" time.</summary>
public class PcUptimeRegressionTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly DateOnly Yesterday = new(2026, 11, 30);

    [Fact]
    public void Started_today_at_5pm_is_not_reported_as_yesterdays_wake()
    {
        // Real sequence: boot 11/30 12:32, sleep 14:10, wake 14:54, shutdown 12/1 00:51, boot 12/1 16:58.
        var events = new List<PowerEvent>
        {
            new(Yesterday.ToDateTime(new TimeOnly(12, 32)), PowerEventKind.Boot),
            new(Yesterday.ToDateTime(new TimeOnly(14, 10)), PowerEventKind.Sleep),
            new(Yesterday.ToDateTime(new TimeOnly(14, 54)), PowerEventKind.Wake),
            new(Today.ToDateTime(new TimeOnly(0, 51)), PowerEventKind.Shutdown),
            new(Today.ToDateTime(new TimeOnly(16, 58)), PowerEventKind.Boot),
        };
        var now = Today.ToDateTime(new TimeOnly(17, 50));

        var day = PcUptime.ForDay(events, Today, now);

        Assert.Equal(Today.ToDateTime(new TimeOnly(16, 58)), day.FirstStart);
        // 00:00–00:51 before the shutdown, plus 16:58–17:50 now.
        Assert.Equal(TimeSpan.FromMinutes(51 + 52), day.ScreenOn);
    }

    [Fact]
    public void Boot_after_an_unlogged_session_does_not_stretch_it_across_the_gap()
    {
        // No shutdown was logged for the first session (forced power-off), so it must not be
        // counted up to the next boot.
        var events = new List<PowerEvent>
        {
            new(Today.ToDateTime(new TimeOnly(8, 0)), PowerEventKind.Boot),
            new(Today.ToDateTime(new TimeOnly(15, 0)), PowerEventKind.Boot),
            new(Today.ToDateTime(new TimeOnly(17, 0)), PowerEventKind.Shutdown),
        };

        var day = PcUptime.ForDay(events, Today, Today.ToDateTime(new TimeOnly(23, 0)));

        Assert.Equal(TimeSpan.FromHours(2), day.ScreenOn);
        Assert.Equal(Today.ToDateTime(new TimeOnly(15, 0)), day.FirstStart);
    }
}
