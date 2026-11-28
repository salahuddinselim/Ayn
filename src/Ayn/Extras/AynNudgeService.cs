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

    public void Show(string key, string title, string message, int priority = AynNudgePriority.Info,
        TimeSpan? cooldown = null)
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
        CapsuleWindow.ShowToast(title, message);
    }
}
