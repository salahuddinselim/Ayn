using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace WindowsBuddy.Extras.AiModels;

public enum VoiceCommandKind
{
    None,
    OpenTab,
    LogWater,
    StartBreak,
    SkipBreak,
}

/// <summary>A command spoken or typed into the assistant. Only the fields for its kind are set.</summary>
public sealed record VoiceCommand(VoiceCommandKind Kind, string Tab = "", int Amount = 0);

/// <summary>
/// Deterministic command parsing for voice and text. It runs before the chat model, so commands always work even when
/// the chat model is not available. Pure logic, unit-tested.
/// </summary>
public static class VoiceCommandParser
{
    public const int GlassMl = 250;
    public const int DefaultBreakMinutes = 5;

    private static readonly Regex OpenTab = new(
        @"\b(?:open|show|go to|take me to)\s+(?:me\s+)?(?:the\s+|my\s+|a\s+)?(salat|prayer|prayers|mail|email|calendar|breaks?|water|hydration|system|power|home)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex WaterMl = new(
        @"\b(?:drank|drink|log|add|had)\s+(\d{2,4})\s*(?:ml|milliliters?|millilitres?)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex WaterGlass = new(
        @"\b(?:drank|drink|log|add|had)\s+(?:a\s+)?(?:glass|water)(?:\s+of water)?\b|\blog water\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex StartBreak = new(
        @"\bstart\s+(?:a\s+)?break(?:\s+(?:for\s+)?(\d{1,3})\s*(?:min|mins|minutes?))?\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex SkipBreak = new(@"\bskip\s+(?:the\s+|my\s+)?break\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static VoiceCommand Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new VoiceCommand(VoiceCommandKind.None);

        if (SkipBreak.IsMatch(text)) return new VoiceCommand(VoiceCommandKind.SkipBreak);

        var start = StartBreak.Match(text);
        if (start.Success)
        {
            int minutes = start.Groups[1].Success && int.TryParse(start.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var m)
                ? m
                : DefaultBreakMinutes;
            return new VoiceCommand(VoiceCommandKind.StartBreak, Amount: Math.Min(120, Math.Max(1, minutes)));
        }

        var ml = WaterMl.Match(text);
        if (ml.Success && int.TryParse(ml.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
        {
            return new VoiceCommand(VoiceCommandKind.LogWater, Amount: Math.Max(1, amount));
        }
        if (WaterGlass.IsMatch(text)) return new VoiceCommand(VoiceCommandKind.LogWater, Amount: GlassMl);

        var tab = OpenTab.Match(text);
        if (tab.Success) return new VoiceCommand(VoiceCommandKind.OpenTab, Tab: TabFor(tab.Groups[1].Value));

        return new VoiceCommand(VoiceCommandKind.None);
    }

    /// <summary>Maps a spoken place name to a dock tab id.</summary>
    public static string TabFor(string word)
    {
        switch (word.ToLowerInvariant())
        {
            case "salat":
            case "prayer":
            case "prayers":
                return "salat";
            case "mail":
            case "email":
                return "mail";
            case "calendar":
                return "calendar";
            case "break":
            case "breaks":
            case "water":
            case "hydration":
                return "breaks";
            case "system":
            case "power":
                return "system";
            default:
                return "home";
        }
    }
}
