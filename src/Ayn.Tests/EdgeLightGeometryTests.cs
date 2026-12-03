using System;
using System.Linq;
using System.Windows;
using WindowsBuddy.BuddyCapsule.Renderer;
using Xunit;

namespace Ayn.Tests;

// The compositor rejects edge-light geometry with E_INVALIDARG (an ArgumentException in .NET) when a point
// or size is NaN, infinite, or the outline has no points. These tests sweep the outline generator over the
// styles and card sizes the notch can reach, so bad geometry is caught without a live compositor.
public class EdgeLightGeometryTests
{
    public static TheoryData<string> Styles => new TheoryData<string>
    {
        "Circular", "Compact", "Wide", "Minimal", "SquareMinimal", "Dynamic", "Line", "Island"
    };

    [Theory]
    [MemberData(nameof(Styles))]
    public void Outline_IsFiniteAndNonEmpty_ForReachableCardSizes(string style)
    {
        foreach (double width in new[] { 4.0, 5.0, 8.0, 16.0, 40.0, 120.0, 220.0, 380.0, 640.0 })
        foreach (double height in new[] { 4.0, 5.0, 8.0, 16.0, 30.0, 60.0, 120.0 })
        foreach (double radius in new[] { 0.0, 2.0, 8.0, 18.0, 60.0 })
        {
            var outline = EdgeLightOutline.For(style, width, height, radius);
            if (outline == null)
            {
                continue; // Too small to draw: the caller skips it.
            }
            string at = $"{style} {width}x{height} r={radius}";
            Assert.True(outline.Fill != null && outline.Fill.Length > 0, "empty fill at " + at);
            Assert.True(outline.Points != null && outline.Points.Length >= 2, "too few points at " + at);
            Assert.All(outline.Points, p => Assert.True(IsFinite(p), "non-finite point at " + at));
            Assert.All(outline.Fill, p => Assert.True(IsFinite(p), "non-finite fill point at " + at));
            Assert.True(double.IsFinite(outline.FadeTop) && outline.FadeTop >= 0, "bad FadeTop at " + at);
            Assert.True(double.IsFinite(outline.Top), "bad Top at " + at);
            Assert.True(double.IsFinite(outline.Length) && outline.Length >= 0, "bad Length at " + at);
        }
    }

    [Fact]
    public void Outline_ReturnsNull_ForSizesBelowMinimum()
    {
        Assert.Null(EdgeLightOutline.For("Compact", 3.9, 30.0, 8.0));
        Assert.Null(EdgeLightOutline.For("Compact", 120.0, 3.9, 8.0));
    }

    private static bool IsFinite(Point p) => double.IsFinite(p.X) && double.IsFinite(p.Y);
}
