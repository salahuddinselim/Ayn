using System;
using WindowsBuddy.Extras;
using WindowsBuddy.Tools.Personal;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Regression tests for the Breaks &amp; Meals crash. The panel used to request a rebuild from inside its own rebuild
/// (no state recorded first), which recursed until the stack overflowed. These tests pin the decisions that stop it.
/// </summary>
public class Pass7BreakPanelTests
{
    [Fact]
    public void SameState_NeverAsksForARebuild_SoTheRenderCannotRecurse()
    {
        Assert.False(BreaksTool.NeedsRebuild("idle", "idle"));
        Assert.False(BreaksTool.NeedsRebuild("running", "running"));
        Assert.False(BreaksTool.NeedsRebuild("paused", "paused"));
    }

    [Theory]
    [InlineData("", "idle")]
    [InlineData("idle", "running")]
    [InlineData("running", "paused")]
    [InlineData("paused", "idle")]
    public void ChangedState_AsksForOneRebuild(string rendered, string current)
    {
        Assert.True(BreaksTool.NeedsRebuild(rendered, current));
    }

    [Fact]
    public void IdleCountdown_ShowsTheSelectedLength()
    {
        var breaks = new BreakScheduler(TimeSpan.FromMinutes(25));
        Assert.Equal("02:00", BreaksTool.CountdownText(breaks, 2));
        Assert.Equal("15:00", BreaksTool.CountdownText(breaks, 15));
    }

    [Fact]
    public void IdleCountdown_ClampsASelectionOutOfRange()
    {
        var breaks = new BreakScheduler(TimeSpan.FromMinutes(25));
        Assert.Equal("01:00", BreaksTool.CountdownText(breaks, 0));
        Assert.Equal("120:00", BreaksTool.CountdownText(breaks, 500));
    }

    [Fact]
    public void RunningCountdown_ShowsTheLiveReadout()
    {
        var breaks = new BreakScheduler(TimeSpan.FromMinutes(25));
        breaks.StartBreak(5);
        breaks.Tick(TimeSpan.FromSeconds(15), idle: false, DateTime.Now);
        Assert.Equal("04:45", BreaksTool.CountdownText(breaks, 5));
    }
}
