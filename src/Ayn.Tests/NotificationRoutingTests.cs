using WindowsBuddy.BuddyCapsule.Activity;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

/// <summary>A tapped notification opens the page it belongs to.</summary>
public class NotificationRoutingTests
{
    [Theory]
    [InlineData(ActivityType.HydrationReminder, "timer")]
    [InlineData(ActivityType.TimerRunning, "timer")]
    [InlineData(ActivityType.BreakReminder, "breaks")]
    [InlineData(ActivityType.SalatReminder, "salat")]
    [InlineData(ActivityType.MailAlert, "mail")]
    [InlineData(ActivityType.CalendarAlert, "calendar")]
    public void EachReminderType_OpensItsOwnPage(ActivityType type, string tool)
    {
        Assert.Equal(tool, AynNudgeRouting.ToolFor(type));
    }

    [Fact]
    public void TypesWithoutAPage_OpenNothingByThemselves()
    {
        Assert.Null(AynNudgeRouting.ToolFor(ActivityType.Media));
    }
}
