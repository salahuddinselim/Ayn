using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WindowsBuddy.BuddyCapsule.Renderer;

/// <summary>
/// The Ayn mark, matching logo/gemini-svg.svg (256-unit grid): a black rounded tile
/// with two white pills. Identical in every theme so the brand stays one shape.
/// </summary>
public static class AynBrand
{
    private static readonly SolidColorBrush TileBrush = Freeze(new SolidColorBrush(Color.FromRgb(0, 0, 0)));
    private static readonly SolidColorBrush PillBrush = Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));

    public static DrawingGroup CreateMark(double size, bool light = false)
    {
        var k = size / 256.0;
        var group = new DrawingGroup();
        using (var ctx = group.Open())
        {
            ctx.DrawRoundedRectangle(TileBrush, null, new Rect(0, 0, size, size), 64 * k, 64 * k);
            ctx.DrawRoundedRectangle(PillBrush, null, new Rect(76 * k, 88 * k, 38 * k, 80 * k), 19 * k, 19 * k);
            ctx.DrawRoundedRectangle(PillBrush, null, new Rect(142 * k, 88 * k, 38 * k, 80 * k), 19 * k, 19 * k);
        }
        group.Freeze();
        return group;
    }

    public static FrameworkElement CreateLogo(double size, bool light = false)
    {
        var image = new Image
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Source = new DrawingImage(CreateMark(size, light))
        };
        return image;
    }

    public static string Subtitle => "Ayn  ·  العين  ·  by SabrWare";

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }
}
