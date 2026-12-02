using System;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

public class Pass8SkipBreakTests
{
    private static readonly DateTime T0 = new(2026, 12, 2, 10, 0, 0);

    [Fact]
    public void Skip_WithNothingPending_DoesNothing()
    {
        var s = new BreakScheduler(TimeSpan.FromMinutes(25));
        Assert.False(s.Skip());
        Assert.False(s.OnBreak);
        Assert.False(s.ReminderPending);
    }

    [Fact]
    public void Skip_OnAPendingReminder_ClearsItAndStartsTheSessionNow()
    {
        var s = new BreakScheduler(TimeSpan.FromMinutes(1));
        for (int i = 1; i <= 4; i++) s.Tick(TimeSpan.FromSeconds(15), false, T0.AddSeconds(15 * i));
        Assert.True(s.ReminderPending);

        Assert.True(s.Skip());

        Assert.False(s.ReminderPending);
        Assert.False(s.OnBreak);
        Assert.Equal(TimeSpan.Zero, s.Work);
    }

    [Fact]
    public void Skip_DuringABreak_EndsItWithoutCountingItComplete()
    {
        var s = new BreakScheduler(TimeSpan.FromMinutes(25));
        s.StartBreak(5);
        s.Tick(TimeSpan.FromSeconds(15), false, T0);

        Assert.True(s.Skip());

        Assert.False(s.OnBreak);
        Assert.Equal("", s.Countdown);
        Assert.Equal(TimeSpan.Zero, s.Work);
        // A later tick must not report a completed break.
        Assert.Equal(BreakEvent.None, s.Tick(TimeSpan.FromSeconds(15), false, T0.AddSeconds(30)));
    }

    [Fact]
    public void Skip_WhilePaused_EndsTheBreakToo()
    {
        var s = new BreakScheduler(TimeSpan.FromMinutes(25));
        s.StartBreak(5);
        s.Pause();
        Assert.True(s.Skip());
        Assert.False(s.OnBreak);
        Assert.False(s.Paused);
    }

    [Fact]
    public void Skip_Repeated_NeverRaisesAnything_AndNeverRecurses()
    {
        var s = new BreakScheduler(TimeSpan.FromMinutes(25));
        s.StartBreak(2);
        for (int i = 0; i < 50; i++) s.Skip();
        Assert.False(s.OnBreak);
        Assert.False(s.ReminderPending);
    }
}
