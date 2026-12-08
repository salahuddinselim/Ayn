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
    [InlineData("glass", "Silver")]   // the removed Glass appearance opens as White
    [InlineData("Glass", "Silver")]
    [InlineData("", "PureBlack")]
    [InlineData(null, "PureBlack")]
    [InlineData("SomethingNew", "PureBlack")]
    public void SavedAppearance_IsReadBackOrFallsBackToPureBlack(string saved, string expected)
    {
        Assert.Equal(expected, ThemeIdRules.Normalize(saved));
    }

    [Fact]
    public void FourAppearancesAreListed_WithoutGlass()
    {
        Assert.Equal(new[] { "PureBlack", "EmberDark", "Vivid", "Silver" }, ThemeIdRules.Listed);
    }




}
