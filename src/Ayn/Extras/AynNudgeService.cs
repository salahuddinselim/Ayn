using System;
using System.Collections.Generic;
using WindowsBuddy.BuddyCapsule.Core;

namespace WindowsBuddy.Extras;

public static class AynNudgePriority
{
    public const int Info = 10;
    public const int Ai = 20;
    public const int Meal = 30;
    public const int Break = 40;
    public const int Salat = 50;
}

public sealed class AynNudgeService
{
    private readonly object _gate = new();
    private readonly Dictionary<string, DateTime> _lastByKey = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastHighPriority;
    private int _lastPriority;

    public static AynNudgeService Instance { get; } = new();

    /// <param name="chime">Sound for this notification. Null uses the chime for its notch type.</param>
    public void Show(string key, string title, string message, int priority = AynNudgePriority.Info,
        TimeSpan? cooldown = null, WindowsBuddy.BuddyCapsule.Activity.AlertChime? chime = null)
    {
        var now = DateTime.UtcNow;
        var window = cooldown ?? TimeSpan.FromSeconds(30);
        lock (_gate)
        {
            if (_lastByKey.TryGetValue(key, out var last) && now - last < window) return;
            if (priority < _lastPriority && now - _lastHighPriority < TimeSpan.FromSeconds(5)) return;
            _lastByKey[key] = now;
            _lastHighPriority = now;
            _lastPriority = priority;
        }
        // Shown in the resting notch pill. ReminderDelivery falls back to a toast only if the notch cannot show it.
        var type = AynNudgeRouting.TypeFor(priority);
        WindowsBuddy.BuddyCapsule.Activity.ReminderDelivery.Deliver(type, delegate
        {
            WindowsBuddy.BuddyCapsule.Activity.PillActivityArbiter.Instance.PublishNudge(
                key, type, title, message, AynNudgeRouting.GlyphFor(type), AynNudgeRouting.ToolFor(type), TimeSpan.FromSeconds(8));
        }, title, message, null, alwaysToast: false, chime: chime);
    }
}

/// <summary>Maps a nudge priority to the notch pill it uses. Pure logic, unit-tested.</summary>
public static class AynNudgeRouting
{
    public static WindowsBuddy.BuddyCapsule.Activity.ActivityType TypeFor(int priority) => priority switch
    {
        AynNudgePriority.Salat => WindowsBuddy.BuddyCapsule.Activity.ActivityType.SalatReminder,
        AynNudgePriority.Break => WindowsBuddy.BuddyCapsule.Activity.ActivityType.BreakReminder,
        AynNudgePriority.Meal => WindowsBuddy.BuddyCapsule.Activity.ActivityType.BreakReminder,
        _ => WindowsBuddy.BuddyCapsule.Activity.ActivityType.CompanionMessage,
    };

    /// <summary>Glyph names must exist in NotchGlyphs; an unknown name would draw a blank icon.</summary>
    public static string GlyphFor(WindowsBuddy.BuddyCapsule.Activity.ActivityType type) => type switch
    {
        WindowsBuddy.BuddyCapsule.Activity.ActivityType.SalatReminder => "bell",
        WindowsBuddy.BuddyCapsule.Activity.ActivityType.BreakReminder => "timer",
        WindowsBuddy.BuddyCapsule.Activity.ActivityType.MailAlert => "message",
        WindowsBuddy.BuddyCapsule.Activity.ActivityType.CalendarAlert => "calendar",
        _ => "message",
    };

    /// <summary>
    /// Tapping a notification opens the page it belongs to. Water and timers open the Timer page (where water is
    /// logged), breaks and salat open their own pages, and mail and calendar open theirs.
    /// </summary>
    public static string ToolFor(WindowsBuddy.BuddyCapsule.Activity.ActivityType type) => type switch
    {
        WindowsBuddy.BuddyCapsule.Activity.ActivityType.MailAlert => "mail",
        WindowsBuddy.BuddyCapsule.Activity.ActivityType.CalendarAlert => "calendar",
        WindowsBuddy.BuddyCapsule.Activity.ActivityType.HydrationReminder => "timer",
        WindowsBuddy.BuddyCapsule.Activity.ActivityType.TimerRunning => "timer",
        WindowsBuddy.BuddyCapsule.Activity.ActivityType.BreakReminder => "breaks",
        WindowsBuddy.BuddyCapsule.Activity.ActivityType.SalatReminder => "salat",
        _ => null,
    };
}
