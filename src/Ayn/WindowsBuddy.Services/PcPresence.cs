using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Microsoft.Win32;
using WindowsBuddy.Core;

namespace WindowsBuddy.Services;

/// <summary>A span of time the screen was locked.</summary>
public sealed record LockSpan(DateTime Start, DateTime End);

/// <summary>
/// Locked time for a day, from the Windows session-lock events. Pure math, so it is unit-tested.
/// Spans are clipped to the day; open spans end at <paramref name="now"/>.
/// </summary>
public static class LockMath
{
    public static TimeSpan LockedOn(IEnumerable<LockSpan> spans, DateOnly day, DateTime now)
    {
        var dayStart = day.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        var total = TimeSpan.Zero;
        foreach (var s in spans)
        {
            var start = s.Start < dayStart ? dayStart : s.Start;
            var end = s.End > dayEnd ? dayEnd : s.End;
            if (end > start) total += end - start;
        }
        return total;
    }
}

/// <summary>
/// Records when the screen was locked and unlocked (Windows session switch events), and writes a heartbeat
/// file every minute so Ayn knows when it was last running. Everything stays in the user's data folder.
/// </summary>
public static class PcPresence
{
    private const int KeepDays = 8;
    private static readonly object Gate = new();
    private static List<LockSpan> _spans = new();
    private static DateTime? _lockedSince;
    private static Timer _heartbeat;
    private static bool _started;

    private static string LockFile => Path.Combine(AppPaths.DataDir, "locks.json");
    public static string HeartbeatFile => Path.Combine(AppPaths.DataDir, "heartbeat.txt");

    /// <summary>Last time Ayn wrote its heartbeat, or null if it never ran.</summary>
    public static DateTime? LastHeartbeat
    {
        get
        {
            try
            {
                return File.Exists(HeartbeatFile) && DateTime.TryParse(File.ReadAllText(HeartbeatFile).Trim(), out var t) ? t : null;
            }
            catch
            {
                return null;
            }
        }
    }

    public static void Start()
    {
        if (_started) return;
        _started = true;
        Load();
        SystemEvents.SessionSwitch += OnSessionSwitch;
        _heartbeat = new Timer(_ => Beat(), null, TimeSpan.Zero, TimeSpan.FromMinutes(1));
    }

    public static void Stop()
    {
        if (!_started) return;
        _started = false;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _heartbeat?.Dispose();
        _heartbeat = null;
    }

    /// <summary>Locked time today, including a lock that is still running.</summary>
    public static TimeSpan LockedToday(DateTime now)
    {
        lock (Gate)
        {
            var spans = _spans.ToList();
            if (_lockedSince.HasValue) spans.Add(new LockSpan(_lockedSince.Value, now));
            return LockMath.LockedOn(spans, DateOnly.FromDateTime(now), now);
        }
    }

    internal static void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        lock (Gate)
        {
            if (e.Reason == SessionSwitchReason.SessionLock)
            {
                _lockedSince ??= DateTime.Now;
            }
            else if (e.Reason == SessionSwitchReason.SessionUnlock && _lockedSince.HasValue)
            {
                _spans.Add(new LockSpan(_lockedSince.Value, DateTime.Now));
                _lockedSince = null;
                Prune();
                Save();
            }
        }
    }

    private static void Beat()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            File.WriteAllText(HeartbeatFile, DateTime.Now.ToString("o"));
        }
        catch
        {
            // A missed heartbeat is harmless.
        }
    }

    private static void Prune()
    {
        var cutoff = DateTime.Now.AddDays(-KeepDays);
        _spans = _spans.Where(s => s.End >= cutoff).ToList();
    }

    private static void Load()
    {
        try
        {
            if (!File.Exists(LockFile)) return;
            _spans = JsonSerializer.Deserialize<List<LockSpan>>(File.ReadAllText(LockFile)) ?? new List<LockSpan>();
        }
        catch
        {
            _spans = new List<LockSpan>();
        }
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            File.WriteAllText(LockFile, JsonSerializer.Serialize(_spans));
        }
        catch
        {
            // Lock history is best effort.
        }
    }
}
