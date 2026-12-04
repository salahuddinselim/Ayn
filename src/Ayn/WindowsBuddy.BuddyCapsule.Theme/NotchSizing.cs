using System;

namespace WindowsBuddy.BuddyCapsule.Theme;

/// <summary>
/// The one place that decides how big the resting notch is. Every notch style gets its base size here, the scale
/// comes from one resolver, and every result is clamped to the same bounds, so a style, a size preset or a DPI
/// change cannot push the notch below its minimum or above its maximum.
/// All values are device-independent units (WPF DIPs); Windows applies DPI scaling to them, so the notch keeps the
/// same proportions at 100%, 125% and 150%.
/// </summary>
public static class NotchSizing
{
    /// <summary>The scale the settings slider allows.</summary>
    public const double MinScale = 0.9;
    public const double MaxScale = 1.2;

    /// <summary>Smallest and largest resting width, in DIPs, for every style and scale.</summary>
    public const double MinWidth = 150.0;
    public const double MaxWidth = 400.0;

    /// <summary>Smallest and largest resting height, in DIPs, for every style and scale.</summary>
    public const double MinHeight = 24.0;
    public const double MaxHeight = 48.0;

    /// <summary>The width the profile widths were designed against (the Default style). Profile widths scale from it.</summary>
    public const double DesignWidth = 228.0;

    /// <summary>The style names the notch understands. Anything else is treated as "Default".</summary>
    public static readonly string[] Styles = { "Default", "Compact", "Wide", "Circular", "Minimal", "SquareMinimal", "Dynamic", "Line", "Island" };

    /// <summary>
    /// The scale in effect. A stored slider value wins when there is one (the slider writes it); otherwise the
    /// Small / Large preset applies. Always returned within <see cref="MinScale"/> and <see cref="MaxScale"/>.
    /// </summary>
    public static double ResolveScale(double storedScale, string size)
    {
        if (storedScale > 0.0)
        {
            return Clamp(Math.Round(storedScale, 2), MinScale, MaxScale);
        }
        if (string.Equals(size, "Small", StringComparison.Ordinal)) return MinScale;
        if (string.Equals(size, "Large", StringComparison.Ordinal)) return 1.1;
        return 1.0;
    }

    /// <summary>The style name, or "Default" for an unknown or empty one.</summary>
    public static string NormalizeStyle(string style)
    {
        foreach (var known in Styles)
        {
            if (string.Equals(style, known, StringComparison.OrdinalIgnoreCase)) return known;
        }
        return "Default";
    }

    /// <summary>The resting width for a style at a scale, within the bounds.</summary>
    public static double CollapsedWidth(string style, double scale)
    {
        return Clamp(Math.Round(BaseWidth(NormalizeStyle(style)) * ClampScale(scale)), MinWidth, MaxWidth);
    }

    /// <summary>The resting height for a style at a scale, within the bounds. Island keeps its 5 DIP top margin unscaled.</summary>
    public static double CollapsedHeight(string style, double scale)
    {
        var normalized = NormalizeStyle(style);
        var s = ClampScale(scale);
        var baseHeight = BaseHeight(normalized);
        double scaled = normalized == "Island"
            ? Math.Round((baseHeight - 5.0) * s) + 5.0
            : Math.Round(baseHeight * s);
        return Clamp(scaled, MinHeight, MaxHeight);
    }

    /// <summary>A profile width (a card or a message width designed against the Default notch) at the current notch width.</summary>
    public static double ScaleProfileWidth(double profileWidth, double collapsedWidth)
    {
        return Math.Round(profileWidth * collapsedWidth / DesignWidth);
    }

    public static double ClampScale(double scale)
    {
        if (double.IsNaN(scale) || double.IsInfinity(scale)) return 1.0;
        return Clamp(scale, MinScale, MaxScale);
    }

    private static double BaseWidth(string style) => style switch
    {
        "Compact" => 210.0,
        "Wide" => 320.0,
        "Circular" => 255.0,
        "Minimal" or "SquareMinimal" => 240.0,
        "Dynamic" => 270.0,
        "Line" => 236.0,
        "Island" => 240.0,
        _ => DesignWidth,
    };

    private static double BaseHeight(string style) => style switch
    {
        "Compact" => 30.0,
        "Wide" => 36.0,
        "Circular" => 35.0,
        "Minimal" or "SquareMinimal" => 32.0,
        "Dynamic" => 35.0,
        "Line" => 26.0,
        "Island" => 40.0,
        _ => 35.0,
    };

    private static double Clamp(double value, double min, double max) => Math.Min(max, Math.Max(min, value));
}
