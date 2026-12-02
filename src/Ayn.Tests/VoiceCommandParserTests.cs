using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

public class VoiceCommandParserTests
{
    [Theory]
    [InlineData("open salat", "salat")]
    [InlineData("show me the prayer times", "salat")]
    [InlineData("go to mail", "mail")]
    [InlineData("open my email", "mail")]
    [InlineData("open calendar", "calendar")]
    [InlineData("take me to breaks", "breaks")]
    [InlineData("show water", "breaks")]
    [InlineData("open system", "system")]
    public void OpenTab_MapsSpokenPlacesToTabs(string text, string tab)
    {
        var cmd = VoiceCommandParser.Parse(text);
        Assert.Equal(VoiceCommandKind.OpenTab, cmd.Kind);
        Assert.Equal(tab, cmd.Tab);
    }

    [Theory]
    [InlineData("I drank 250 ml", 250)]
    [InlineData("log 500 ml of water", 500)]
    [InlineData("add 330 milliliters", 330)]
    public void LogWater_ReadsTheMillilitres(string text, int ml)
    {
        var cmd = VoiceCommandParser.Parse(text);
        Assert.Equal(VoiceCommandKind.LogWater, cmd.Kind);
        Assert.Equal(ml, cmd.Amount);
    }

    [Theory]
    [InlineData("I drank a glass of water")]
    [InlineData("log water")]
    [InlineData("add water")]
    public void LogWater_WithoutAmount_IsOneGlass(string text)
    {
        var cmd = VoiceCommandParser.Parse(text);
        Assert.Equal(VoiceCommandKind.LogWater, cmd.Kind);
        Assert.Equal(VoiceCommandParser.GlassMl, cmd.Amount);
    }

    [Theory]
    [InlineData("start a break", 5)]
    [InlineData("start break", 5)]
    [InlineData("start a break for 10 minutes", 10)]
    [InlineData("start break 15 min", 15)]
    [InlineData("start a break for 500 minutes", 120)]
    public void StartBreak_ReadsTheLengthAndClampsIt(string text, int minutes)
    {
        var cmd = VoiceCommandParser.Parse(text);
        Assert.Equal(VoiceCommandKind.StartBreak, cmd.Kind);
        Assert.Equal(minutes, cmd.Amount);
    }

    [Theory]
    [InlineData("skip break")]
    [InlineData("skip the break")]
    [InlineData("Skip my break please")]
    public void SkipBreak_IsRecognised(string text)
    {
        Assert.Equal(VoiceCommandKind.SkipBreak, VoiceCommandParser.Parse(text).Kind);
    }

    [Theory]
    [InlineData("What is a good first step to plan my day?")]
    [InlineData("Tell me a joke")]
    [InlineData("")]
    [InlineData("   ")]
    public void ChatQuestions_AreNotCommands(string text)
    {
        Assert.Equal(VoiceCommandKind.None, VoiceCommandParser.Parse(text).Kind);
    }

    [Fact]
    public void Commands_TakePriorityOverChatRouting()
    {
        // "open mail" must open the tab, not produce a mail summary.
        Assert.Equal(VoiceCommandKind.OpenTab, VoiceCommandParser.Parse("open mail").Kind);
    }
}
