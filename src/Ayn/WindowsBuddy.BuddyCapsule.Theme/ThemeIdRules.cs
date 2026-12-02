namespace WindowsBuddy.BuddyCapsule.Theme;

/// <summary>
/// The five appearances offered in Settings -> Appearance, and how a saved value is read back. No WPF here, so it
/// can be unit-tested without a window.
/// </summary>
public static class ThemeIdRules
{
    public const string PureBlack = "PureBlack";
    public const string EmberDark = "EmberDark";
    public const string Vivid = "Vivid";
    public const string Silver = "Silver";
    public const string Glass = "Glass";

    /// <summary>The appearances shown as cards in Settings -> Appearance, in their original order.</summary>
    public static readonly string[] Listed = { PureBlack, EmberDark, Vivid, Silver, Glass };

    /// <summary>
    /// Returns the saved appearance when it is one of the five. Empty or unknown values fall back to Pure Black,
    /// so a damaged setting can never leave the notch without a theme.
    /// </summary>
    public static string Normalize(string saved)
    {
        if (string.IsNullOrWhiteSpace(saved)) return PureBlack;
        foreach (var id in Listed)
        {
            if (string.Equals(id, saved.Trim(), System.StringComparison.OrdinalIgnoreCase)) return id;
        }
        return PureBlack;
    }
}
