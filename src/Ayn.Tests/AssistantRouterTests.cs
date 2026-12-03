using System;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>Tool routing for the voice assistant: which request goes to which tool.</summary>
public class AssistantRouterTests
{
    [Theory]
    [InlineData("Do I have any unread email?", AssistantIntent.UnreadMail)]
    [InlineData("check my inbox", AssistantIntent.UnreadMail)]
    [InlineData("আমার নতুন ইমেইল আছে?", AssistantIntent.UnreadMail)]
    [InlineData("What is on my calendar today?", AssistantIntent.TodayEvents)]
    [InlineData("Do I have a meeting later?", AssistantIntent.TodayEvents)]
    [InlineData("What are my open tasks?", AssistantIntent.OpenTasks)]
    [InlineData("আমার টাস্ক কী কী?", AssistantIntent.OpenTasks)]
    [InlineData("add task buy milk", AssistantIntent.AddTask)]
    [InlineData("Add todo call the bank", AssistantIntent.AddTask)]
    [InlineData("What's the next salat?", AssistantIntent.NextSalat)]
    [InlineData("when is the next prayer", AssistantIntent.NextSalat)]
    [InlineData("what's the weather today", AssistantIntent.Weather)]
    [InlineData("how much screen time today", AssistantIntent.ScreenTime)]
    [InlineData("What is a good first step to plan my day?", AssistantIntent.Chat)]
    [InlineData("what is the capital of France?", AssistantIntent.Chat)]
    [InlineData("how to do a push up?", AssistantIntent.Chat)]
    [InlineData("good morning, explain photosynthesis", AssistantIntent.Chat)]
    [InlineData("what is the temperature of the sun?", AssistantIntent.Chat)]
    [InlineData("what is an email?", AssistantIntent.Chat)]
    [InlineData("what is a task list good for?", AssistantIntent.Chat)]
    [InlineData("write a short poem about rain", AssistantIntent.Chat)]
    [InlineData("translate good morning into Bengali", AssistantIntent.Chat)]
    [InlineData("কাজ কী?", AssistantIntent.Chat)]
    [InlineData("what is the weather in Dhaka?", AssistantIntent.Weather)]
    [InlineData("what is the next salat?", AssistantIntent.NextSalat)]
    [InlineData("what is my screen time today?", AssistantIntent.ScreenTime)]
    [InlineData("give me my morning briefing", AssistantIntent.MorningBriefing)]
    [InlineData("what are my emails today?", AssistantIntent.UnreadMail)]
    [InlineData("", AssistantIntent.Chat)]
    public void Route_ChoosesTheRightTool(string text, AssistantIntent expected)
    {
        Assert.Equal(expected, AssistantRouter.Route(text));
    }

    [Fact]
    public void TaskTitle_ReturnsTheTextAfterTheCommand()
    {
        Assert.Equal("buy milk", AssistantRouter.TaskTitle("Add task buy milk"));
        Assert.Equal("call the bank", AssistantRouter.TaskTitle("add todo call the bank"));
    }

    [Fact]
    public void TaskTitle_IsNullForOtherText()
    {
        Assert.Null(AssistantRouter.TaskTitle("what are my tasks"));
    }

    [Fact]
    public void NextSalat_PicksTheFirstPrayerAfterNow()
    {
        var now = new DateTime(2026, 12, 5, 13, 0, 0);
        var prayers = new[]
        {
            new WindowsBuddy.Extras.AynPrayerTime("Dhuhr", new DateTime(2026, 12, 5, 12, 10, 0)),
            new WindowsBuddy.Extras.AynPrayerTime("Asr", new DateTime(2026, 12, 5, 15, 30, 0)),
            new WindowsBuddy.Extras.AynPrayerTime("Maghrib", new DateTime(2026, 12, 5, 17, 20, 0)),
        };
        Assert.Equal("Next Salat: Asr at 3:30 PM", AssistantTools.NextSalat(prayers, now));
    }

    [Fact]
    public void NextSalat_SaysWhenNoPrayerIsLeft()
    {
        var late = new DateTime(2026, 12, 5, 23, 0, 0);
        var prayers = new[] { new WindowsBuddy.Extras.AynPrayerTime("Isha", new DateTime(2026, 12, 5, 19, 0, 0)) };
        Assert.Equal("No prayer left today.", AssistantTools.NextSalat(prayers, late));
    }

    [Fact]
    public void WeatherSummary_SaysUnavailableWithoutData()
    {
        Assert.Equal("Weather is not available right now.", AssistantTools.WeatherSummary(null));
    }

    [Fact]
    public void AddTask_WithoutTitle_AsksForOne()
    {
        Assert.Equal("Say the task after 'add task'.", AssistantTools.AddTask(null));
    }
}
