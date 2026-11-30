using System;
using System.Collections.Generic;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

/// <summary>Mail and Calendar alert rules: when an alert is due and when it is not.</summary>
public class AlertRulesTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 10, 0, 0);

    [Fact]
    public void EventInTheNextTenMinutes_IsDue()
    {
        var e = new GoogleEvent("Standup", Now.AddMinutes(8), null, false);
        Assert.Single(AlertRules.DueSoon(new[] { e }, Now, new HashSet<string>()));
    }

    [Fact]
    public void EventLaterThanTenMinutes_IsNotDue()
    {
        var e = new GoogleEvent("Review", Now.AddMinutes(30), null, false);
        Assert.Empty(AlertRules.DueSoon(new[] { e }, Now, new HashSet<string>()));
    }

    [Fact]
    public void EventAlreadyStarted_IsNotDue()
    {
        var e = new GoogleEvent("Past", Now.AddMinutes(-2), null, false);
        Assert.Empty(AlertRules.DueSoon(new[] { e }, Now, new HashSet<string>()));
    }

    [Fact]
    public void AlreadyAlertedEvent_IsNotRepeated()
    {
        var e = new GoogleEvent("Standup", Now.AddMinutes(8), null, false);
        var alerted = new HashSet<string> { AlertRules.Key(e) };
        Assert.Empty(AlertRules.DueSoon(new[] { e }, Now, alerted));
    }

    [Fact]
    public void AllDayEvent_IsNotAnAlert()
    {
        var e = new GoogleEvent("Holiday", Now.Date, Now.Date.AddDays(1), true);
        Assert.Empty(AlertRules.DueSoon(new[] { e }, Now, new HashSet<string>()));
    }

    [Fact]
    public void NewMail_AlertsOnlyWhenCountGoesUp()
    {
        Assert.False(AlertRules.NewMail(null, 5));   // first reading never alerts
        Assert.False(AlertRules.NewMail(5, 5));
        Assert.False(AlertRules.NewMail(5, 3));
        Assert.True(AlertRules.NewMail(3, 4));
    }
}