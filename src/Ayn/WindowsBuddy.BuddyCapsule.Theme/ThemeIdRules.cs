namespace WindowsBuddy.BuddyCapsule.Theme;

/// <summary>
/// The four appearances offered in Settings -> Appearance, and how a saved value is read back. No WPF here, so it
/// can be unit-tested without a window. The light appearance keeps the id "Silver" so saved settings still match; it
/// is shown as "White".
/// </summary>
public static class ThemeIdRules
{
    public const string PureBlack = "PureBlack";
    public const string EmberDark = "EmberDark";
    public const string Vivid = "Vivid";
    public const string Silver = "Silver";
    /// <summary>The removed Glass appearance. A saved "Glass" opens as White, the nearest light look.</summary>
    public const string RetiredGlass = "Glass";

    /// <summary>The appearances shown as cards in Settings -> Appearance, in their original order.</summary>
    public static readonly string[] Listed = { PureBlack, EmberDark, Vivid, Silver };

    /// <summary>
    /// Returns the saved appearance when it is one of the four. The removed Glass appearance becomes White (id
    /// "Silver"). Empty or unknown values fall back to Pure Black, so a damaged setting can never leave the notch
    /// without a theme.
    /// </summary>
    public static string Normalize(string saved)
    {
        if (string.IsNullOrWhiteSpace(saved)) return PureBlack;
        if (string.Equals(saved.Trim(), RetiredGlass, System.StringComparison.OrdinalIgnoreCase)) return Silver;
        foreach (var id in Listed)
        {
            if (string.Equals(id, saved.Trim(), System.StringComparison.OrdinalIgnoreCase)) return id;
        }
        return PureBlack;
    }
}
