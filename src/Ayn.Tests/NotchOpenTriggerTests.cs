using WindowsBuddy.Tools;
using Xunit;

namespace Ayn.Tests;

public class NotchOpenTriggerTests
{
    [Theory]
    [InlineData(NotchOpenTrigger.Hover, NotchExpandSource.Hover, true)]
    [InlineData(NotchOpenTrigger.Hover, NotchExpandSource.Click, false)]
    [InlineData(NotchOpenTrigger.Click, NotchExpandSource.Hover, false)]
    [InlineData(NotchOpenTrigger.Click, NotchExpandSource.Click, true)]
    [InlineData(NotchOpenTrigger.Both, NotchExpandSource.Hover, true)]
    [InlineData(NotchOpenTrigger.Both, NotchExpandSource.Click, true)]
    public void AllowsExpand_FollowsTheSelectedTrigger(NotchOpenTrigger trigger, NotchExpandSource source, bool expected)
    {
        Assert.Equal(expected, NotchOpenTriggerRules.AllowsExpand(trigger, source));
    }

    [Fact]
    public void Default_IsBoth_WhenNothingIsSaved()
    {
        Assert.Equal("both", NotchOpenTriggerRules.DefaultStored);
        Assert.Equal(NotchOpenTrigger.Both, NotchOpenTriggerRules.Parse(null));
        Assert.Equal(NotchOpenTrigger.Both, NotchOpenTriggerRules.Parse(""));
    }

    [Theory]
    [InlineData("hover", "hover")]
    [InlineData("CLICK", "click")]
    [InlineData(" Both ", "both")]
    [InlineData("garbage", "both")]
    public void Normalize_MapsKnownValuesAndFallsBackToBoth(string raw, string expected)
    {
        Assert.Equal(expected, NotchOpenTriggerRules.Normalize(raw));
    }

    [Fact]
    public void Parse_MatchesTheEnum()
    {
        Assert.Equal(NotchOpenTrigger.Hover, NotchOpenTriggerRules.Parse("hover"));
        Assert.Equal(NotchOpenTrigger.Click, NotchOpenTriggerRules.Parse("click"));
        Assert.Equal(NotchOpenTrigger.Both, NotchOpenTriggerRules.Parse("both"));
    }

    [Theory]
    [InlineData("calendar", "DockTab_Calendar")]
    [InlineData("mail", "DockTab_Mail")]
    [InlineData("todo", "DockTab_Todo")]
    [InlineData("qr", "DockTab_Qr")]
    public void DockAutomationId_IsDeterministic(string toolId, string expected)
    {
        Assert.Equal(expected, NotchOpenTriggerRules.DockAutomationId(toolId));
    }
}
