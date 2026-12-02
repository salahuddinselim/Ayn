using System;
using System.Collections.Generic;
using WindowsBuddy.Extras;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

public class Step4CalendarMailTests
{
    private static CalendarOccurrence Event(DateTime start, string title, bool allDay = false) =>
        new(title, start, start.AddHours(1), allDay, "");

    [Fact]
    public void Horizon_IsFourteenDays()
    {
        Assert.Equal(14, AssistantTools.CalendarHorizonDays);
    }

    [Fact]
    public void Horizon_ReportsAnEventFiveDaysAhead()
    {
        var now = new DateTime(2026, 12, 2, 17, 0, 0);
        var events = new List<CalendarOccurrence> { Event(new DateTime(2026, 12, 5, 11, 45, 0), "Start Discrete math") };
        var text = AssistantTools.CalendarHorizonSummary(events, now, 14, cached: false);
        Assert.Contains("Today: nothing scheduled", text);
        Assert.Contains("Coming up:", text);
        Assert.Contains("Sat 5 Dec 11:45 AM Start Discrete math", text);
    }

    [Fact]
    public void Horizon_ListsTodayFirst()
    {
        var now = new DateTime(2026, 12, 2, 8, 0, 0);
        var events = new List<CalendarOccurrence>
        {
            Event(new DateTime(2026, 12, 5, 11, 45, 0), "Discrete math"),
            Event(new DateTime(2026, 12, 2, 14, 0, 0), "Team sync"),
        };
        var text = AssistantTools.CalendarHorizonSummary(events, now, 14, cached: false);
        Assert.StartsWith("Today: 2:00 PM Team sync", text);
        Assert.Contains("Coming up: Sat 5 Dec", text);
    }

    [Fact]
    public void Horizon_ExcludesEventsBeyondTheWindow()
    {
        var now = new DateTime(2026, 12, 2, 8, 0, 0);
        var events = new List<CalendarOccurrence> { Event(new DateTime(2026, 12, 30, 9, 0, 0), "Far away") };
        Assert.Equal("Nothing scheduled in the next 14 days.", AssistantTools.CalendarHorizonSummary(events, now, 14, cached: false));
    }

    [Fact]
    public void Horizon_MarksCachedAnswers()
    {
        var now = new DateTime(2026, 12, 2, 8, 0, 0);
        var text = AssistantTools.CalendarHorizonSummary(new List<CalendarOccurrence>(), now, 14, cached: true);
        Assert.EndsWith("(cached)", text);
    }

    [Theory]
    [InlineData("What are the notes or agenda from my emails?", AssistantIntent.EmailAgenda)]
    [InlineData("email agenda", AssistantIntent.EmailAgenda)]
    [InlineData("What's on my calendar?", AssistantIntent.TodayEvents)]
    [InlineData("Check my emails", AssistantIntent.UnreadMail)]
    public void Router_SendsAgendaQuestionsToTheEmailAgendaTool(string text, AssistantIntent expected)
    {
        Assert.Equal(expected, AssistantRouter.Route(text));
    }
}
