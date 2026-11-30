using System;
using System.Collections.Generic;
using WindowsBuddy.Services;
using Xunit;

namespace Ayn.Tests;

/// <summary>Locked time per day, clipped at midnight, open locks counted up to now.</summary>
public class LockTrackingTests
{
    private static readonly DateOnly Day = new(2026, 11, 30);

    [Fact]
    public void SimpleSpan_CountsItsLength()
    {
        var spans = new List<LockSpan> { new(new DateTime(2026, 11, 30, 10, 0, 0), new DateTime(2026, 11, 30, 10, 45, 0)) };
        Assert.Equal(TimeSpan.FromMinutes(45), LockMath.LockedOn(spans, Day, new DateTime(2026, 11, 30, 23, 0, 0)));
    }

    [Fact]
    public void SpanCrossingMidnight_CountsOnlyTodaysPart()
    {
        var spans = new List<LockSpan> { new(new DateTime(2026, 11, 29, 23, 30, 0), new DateTime(2026, 11, 30, 0, 30, 0)) };
        Assert.Equal(TimeSpan.FromMinutes(30), LockMath.LockedOn(spans, Day, new DateTime(2026, 11, 30, 12, 0, 0)));
    }

    [Fact]
    public void OtherDay_CountsNothing()
    {
        var spans = new List<LockSpan> { new(new DateTime(2026, 11, 28, 9, 0, 0), new DateTime(2026, 11, 28, 10, 0, 0)) };
        Assert.Equal(TimeSpan.Zero, LockMath.LockedOn(spans, Day, new DateTime(2026, 11, 30, 12, 0, 0)));
    }
}