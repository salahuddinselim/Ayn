using System;
using System.Linq;
using WindowsBuddy.BuddyCapsule.Theme;
using Xunit;

namespace Ayn.Tests;

/// <summary>Resting notch size: every style, every scale, and the DPI-independent bounds.</summary>
public class NotchSizingTests
{
    private static readonly double[] Scales = { 0.9, 0.95, 1.0, 1.05, 1.1, 1.15, 1.2 };

    [Theory]
    [InlineData("Default", 0.9, 205)]
    [InlineData("Default", 1.0, 228)]
    [InlineData("Default", 1.2, 274)]
    [InlineData("Compact", 1.0, 210)]
    [InlineData("Wide", 1.0, 320)]
    [InlineData("Line", 1.0, 236)]
    [InlineData("Island", 1.0, 240)]
    public void Width_MatchesTheDesignedSizeAtEachScale(string style, double scale, double width)
    {
        Assert.Equal(width, NotchSizing.CollapsedWidth(style, scale));
    }

    [Fact]
    public void EveryStyle_AtEveryScale_StaysWithinTheWidthAndHeightBounds()
    {
        foreach (var style in NotchSizing.Styles)
        {
            foreach (var scale in Scales)
            {
                var w = NotchSizing.CollapsedWidth(style, scale);
                var h = NotchSizing.CollapsedHeight(style, scale);
                Assert.InRange(w, NotchSizing.MinWidth, NotchSizing.MaxWidth);
                Assert.InRange(h, NotchSizing.MinHeight, NotchSizing.MaxHeight);
            }
        }
    }

    [Fact]
    public void EveryStyle_GrowsOrHoldsAsTheScaleGrows()
    {
        foreach (var style in NotchSizing.Styles)
        {
            var widths = Scales.Select(s => NotchSizing.CollapsedWidth(style, s)).ToArray();
            var heights = Scales.Select(s => NotchSizing.CollapsedHeight(style, s)).ToArray();
            Assert.True(widths.Zip(widths.Skip(1), (a, b) => b >= a).All(x => x), style + " width shrank as scale grew");
            Assert.True(heights.Zip(heights.Skip(1), (a, b) => b >= a).All(x => x), style + " height shrank as scale grew");
        }
    }

    [Theory]
    [InlineData(-5.0)]
    [InlineData(0.1)]
    [InlineData(9.0)]
    public void OutOfRangeScale_IsClampedToTheSettingsRange(double scale)
    {
        Assert.InRange(NotchSizing.ClampScale(scale), NotchSizing.MinScale, NotchSizing.MaxScale);
        Assert.InRange(NotchSizing.CollapsedWidth("Default", scale), NotchSizing.MinWidth, NotchSizing.MaxWidth);
    }

    [Fact]
    public void NaNScale_FallsBackToTheDefaultSize()
    {
        Assert.Equal(NotchSizing.CollapsedWidth("Default", 1.0), NotchSizing.CollapsedWidth("Default", double.NaN));
    }

    [Theory]
    [InlineData("", "Default")]
    [InlineData(null, "Default")]
    [InlineData("Gigantic", "Default")]
    [InlineData("compact", "Compact")]
    [InlineData("SquareMinimal", "SquareMinimal")]
    public void UnknownStyle_UsesTheDefaultSize(string style, string normalized)
    {
        Assert.Equal(normalized, NotchSizing.NormalizeStyle(style));
        Assert.Equal(NotchSizing.CollapsedWidth(normalized, 1.0), NotchSizing.CollapsedWidth(style, 1.0));
        Assert.Equal(NotchSizing.CollapsedHeight(normalized, 1.0), NotchSizing.CollapsedHeight(style, 1.0));
    }

    [Fact]
    public void StoredSliderScale_WinsOverTheSizePreset()
    {
        Assert.Equal(1.15, NotchSizing.ResolveScale(1.15, "Small"));
        Assert.Equal(1.2, NotchSizing.ResolveScale(1.2, "Large"));
    }

    [Theory]
    [InlineData("Small", 0.9)]
    [InlineData("Medium", 1.0)]
    [InlineData("Large", 1.1)]
    [InlineData("", 1.0)]
    public void WithoutAStoredScale_TheSizePresetApplies(string size, double expected)
    {
        Assert.Equal(expected, NotchSizing.ResolveScale(0.0, size));
    }

    [Fact]
    public void StoredScale_IsClampedAndRounded()
    {
        Assert.Equal(1.2, NotchSizing.ResolveScale(3.0, "Medium"));
        Assert.Equal(1.03, NotchSizing.ResolveScale(1.0333, "Medium"));
    }

    [Fact]
    public void Island_KeepsItsTopMarginUnscaled()
    {
        // Island height is (40 - 5) * scale + 5, so at 1.0 it is 40 and at 1.2 it is 47 (not 48).
        Assert.Equal(40.0, NotchSizing.CollapsedHeight("Island", 1.0));
        Assert.Equal(47.0, NotchSizing.CollapsedHeight("Island", 1.2));
    }

    [Fact]
    public void ProfileWidths_ScaleWithTheNotchWidth()
    {
        Assert.Equal(228.0, NotchSizing.ScaleProfileWidth(228.0, NotchSizing.DesignWidth));
        Assert.Equal(456.0, NotchSizing.ScaleProfileWidth(228.0, NotchSizing.DesignWidth * 2));
    }
}
