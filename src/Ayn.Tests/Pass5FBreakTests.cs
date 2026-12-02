using System;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

public class Pass5FBreakTests
{
    private static readonly DateTime T0 = new(2026, 12, 2, 10, 0, 0);
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(15);

    private static BreakScheduler Session(int workMinutes = 1) => new(TimeSpan.FromMinutes(workMinutes));

    /// <summary>Ticks until the given event, returning how many ticks it took.</summary>
    private static int TickUntil(BreakScheduler s, BreakEvent wanted, DateTime start)
    {
        for (int i = 1; i <= 1000; i++)
        {
            if (s.Tick(Step, idle: false, start.AddSeconds(15 * i)) == wanted) return i;
        }
        throw new InvalidOperationException("event never happened");
    }

    [Fact]
    public void ReminderFiresOnceWhenTheWorkSessionEnds()
    {
        var s = Session(workMinutes: 1);
        int ticks = TickUntil(s, BreakEvent.BreakDue, T0);
        Assert.Equal(4, ticks); // 4 x 15 s = 1 min
        Assert.True(s.ReminderPending);

        // While the reminder is pending, no further reminder fires.
        for (int i = 0; i < 20; i++)
            Assert.Equal(BreakEvent.None, s.Tick(Step, false, T0.AddMinutes(1).AddSeconds(i)));
    }

    [Fact]
    public void Dismissing_AdvancesTheNextDueTime_AndDoesNotRefireAtOnce()
    {
        var s = Session(workMinutes: 1);
        TickUntil(s, BreakEvent.BreakDue, T0);
        s.Dismiss();

        Assert.False(s.ReminderPending);
        Assert.Equal(TimeSpan.Zero, s.Work);
        // The next reminder needs a full new session, not an immediate repeat.
        Assert.Equal(4, TickUntil(s, BreakEvent.BreakDue, T0.AddMinutes(2)));
    }

    [Fact]
    public void ExpiringAnUnansweredReminder_AdvancesTheNextDueTime()
    {
        var s = Session(workMinutes: 1);
        TickUntil(s, BreakEvent.BreakDue, T0);
        var shown = T0.AddMinutes(1);

        Assert.False(s.ExpireReminder(shown.AddSeconds(5)), "not expired yet");
        Assert.True(s.ExpireReminder(shown.Add(BreakScheduler.ReminderLife)));
        Assert.False(s.ReminderPending);
        Assert.Equal(TimeSpan.Zero, s.Work);
    }

    [Fact]
    public void IdleTime_DoesNotCountTowardTheSession()
    {
        var s = Session(workMinutes: 1);
        for (int i = 0; i < 20; i++) s.Tick(Step, idle: true, T0.AddSeconds(i));
        Assert.Equal(TimeSpan.Zero, s.Work);
        Assert.False(s.ReminderPending);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(15)]
    [InlineData(45)]
    public void CustomDuration_RunsForExactlyThatLength(int minutes)
    {
        var s = Session();
        s.StartBreak(minutes);
        Assert.True(s.OnBreak);
        Assert.Equal(minutes * 60, (int)s.BreakLength.TotalSeconds);

        int ticks = TickUntil(s, BreakEvent.BreakComplete, T0);
        Assert.Equal(minutes * 4, ticks);
        Assert.False(s.OnBreak);
        Assert.Equal(TimeSpan.Zero, s.Work);
    }

    [Fact]
    public void Countdown_ReadsMinutesAndSeconds()
    {
        var s = Session();
        s.StartBreak(5);
        Assert.Equal("05:00", s.Countdown);
        s.Tick(Step, false, T0);
        Assert.Equal("04:45", s.Countdown);
    }

    [Fact]
    public void PauseAndResume_HoldTheCountdown()
    {
        var s = Session();
        s.StartBreak(2);
        s.Tick(Step, false, T0);
        s.Pause();
        for (int i = 0; i < 10; i++) s.Tick(Step, false, T0.AddSeconds(15 * (i + 1)));
        Assert.Equal("01:45", s.Countdown);

        s.Resume();
        s.Tick(Step, false, T0.AddMinutes(3));
        Assert.Equal("01:30", s.Countdown);
    }

    [Fact]
    public void EndEarly_ClearsTheBreakAndStartsTheSessionNow()
    {
        var s = Session();
        s.StartBreak(10);
        s.Tick(Step, false, T0);
        s.End();
        Assert.False(s.OnBreak);
        Assert.Equal("", s.Countdown);
        Assert.Equal(TimeSpan.Zero, s.Work);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(1, 1)]
    [InlineData(120, 120)]
    [InlineData(500, 120)]
    public void DurationIsClampedToOneToOneHundredTwenty(int requested, int expected)
    {
        Assert.Equal(expected, BreakScheduler.Clamp(requested));
    }

    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(59, "00:59")]
    [InlineData(60, "01:00")]
    [InlineData(600, "10:00")]
    [InlineData(3723, "62:03")]
    public void Format_IsMinutesAndSeconds(int seconds, string expected)
    {
        Assert.Equal(expected, BreakScheduler.Format(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void PauseDoesNothingOutsideABreak()
    {
        var s = Session();
        s.Pause();
        Assert.False(s.Paused);
    }
}
