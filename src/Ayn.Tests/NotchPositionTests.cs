using WindowsBuddy.BuddyCapsule.Core;
using Xunit;

namespace Ayn.Tests;

/// <summary>The Position setting: the notch sits at the top-left, top-centre or top-right of the screen.</summary>
public class NotchPositionTests
{
    [Theory]
    [InlineData("Left", 0)]
    [InlineData("Center", 560)]
    [InlineData("Right", 1120)]
    [InlineData(null, 560)]
    [InlineData("bogus", 560)]
    public void WindowHugsTheChosenEdge(string position, int expectedX)
    {
        Assert.Equal(expectedX, NotchPositionRules.WindowX(position, 0, 1920, 800));
    }

    [Fact]
    public void WindowFollowsAWorkAreaThatDoesNotStartAtZero()
    {
        // A second monitor to the right, or a taskbar docked on the left.
        Assert.Equal(1920, NotchPositionRules.WindowX("Left", 1920, 3840, 800));
        Assert.Equal(3040, NotchPositionRules.WindowX("Right", 1920, 3840, 800));
    }

    [Fact]
    public void RestingCardSlidesToSixteenPixelsFromTheEdge()
    {
        // 752 px container with 24 px side margin; a 189 px resting card starts centred at 24 + 281.5.
        double left = NotchPositionRules.RestingShift("Left", 752, 189, 24);
        double right = NotchPositionRules.RestingShift("Right", 752, 189, 24);
        Assert.Equal(16.0, 24 + (752 - 189) / 2.0 + left, 3);
        Assert.Equal(-left, right, 3);
        Assert.Equal(0.0, NotchPositionRules.RestingShift("Center", 752, 189, 24));
    }

    [Fact]
    public void OpenPanelNeedsNoSlide()
    {
        // A card as wide as its container only moves by the margin difference (24 - 16 = 8 px). The window applies
        // the slide only while resting, so the open panel itself never moves.
        Assert.Equal(-8.0, NotchPositionRules.RestingShift("Left", 752, 752, 24), 3);
        Assert.Equal(0.0, NotchPositionRules.RestingShift("Left", 752, double.NaN, 24));
    }
}
