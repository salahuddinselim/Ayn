using WindowsBuddy.BuddyCapsule.Activity;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Extras;
using WindowsBuddy.Tools;
using Xunit;

namespace Ayn.Tests;

public class Pass3BTests
{
    [Theory]
    [InlineData("PureBlack", "PureBlack")]
    [InlineData("EmberDark", "EmberDark")]
    [InlineData("vivid", "Vivid")]
    [InlineData("Silver", "Silver")]
    [InlineData("glass", "Glass")]
    [InlineData("", "PureBlack")]
    [InlineData(null, "PureBlack")]
    [InlineData("SomethingNew", "PureBlack")]
    public void SavedAppearance_IsReadBackOrFallsBackToPureBlack(string saved, string expected)
    {
        Assert.Equal(expected, ThemeIdRules.Normalize(saved));
    }

    [Fact]
    public void AllFiveAppearancesAreListed_InOriginalOrder()
    {
        Assert.Equal(new[] { "PureBlack", "EmberDark", "Vivid", "Silver", "Glass" }, ThemeIdRules.Listed);
    }




}
