using System;

namespace WindowsBuddy.Tools;

/// <summary>How the resting notch opens: on hover, on click, or on either. Pure logic, unit-tested.</summary>
public enum NotchOpenTrigger
{
    Hover,
    Click,
    Both,
}

/// <summary>Where an expand request came from. Hover is the pointer entering the pill; Click is a click on it.</summary>
public enum NotchExpandSource
{
    Hover,
    Click,
}

public static class NotchOpenTriggerRules
{
    /// <summary>Stored value when nothing (or something unknown) is saved.</summary>
    public const string DefaultStored = "both";

    /// <summary>Maps any saved or typed value to "hover", "click" or "both". Unknown values give the default.</summary>
    public static string Normalize(string raw)
    {
        switch (raw?.Trim().ToLowerInvariant())
        {
            case "hover":
                return "hover";
            case "click":
                return "click";
            case "both":
                return "both";
            default:
                return DefaultStored;
        }
    }

    public static NotchOpenTrigger Parse(string raw) => Normalize(raw) switch
    {
        "hover" => NotchOpenTrigger.Hover,
        "click" => NotchOpenTrigger.Click,
        _ => NotchOpenTrigger.Both,
    };

    /// <summary>Pointer entry may open the notch (after the dwell) in this mode.</summary>
    public static bool HoverOpens(NotchOpenTrigger trigger) => trigger != NotchOpenTrigger.Click;

    /// <summary>A click on the resting pill may open the notch in this mode.</summary>
    public static bool ClickOpens(NotchOpenTrigger trigger) => trigger != NotchOpenTrigger.Hover;

    /// <summary>Whether a request from <paramref name="source"/> may open the notch in <paramref name="trigger"/> mode.</summary>
    public static bool AllowsExpand(NotchOpenTrigger trigger, NotchExpandSource source) =>
        source == NotchExpandSource.Hover ? HoverOpens(trigger) : ClickOpens(trigger);

    /// <summary>Stable UI Automation id for a dock tab, e.g. "calendar" -> "DockTab_Calendar".</summary>
    public static string DockAutomationId(string toolId)
    {
        if (string.IsNullOrWhiteSpace(toolId)) throw new ArgumentException("A tool id is required.", nameof(toolId));
        var trimmed = toolId.Trim();
        // The AI coding tool's id is "aicoding"; its tab is named AiCoding.
        if (string.Equals(trimmed, "aicoding", StringComparison.OrdinalIgnoreCase)) return "DockTab_AiCoding";
        return "DockTab_" + char.ToUpperInvariant(trimmed[0]) + trimmed.Substring(1);
    }
}
