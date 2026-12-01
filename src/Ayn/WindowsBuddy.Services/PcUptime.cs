using System;
using System.Collections.Generic;
using System.Linq;

namespace WindowsBuddy.Services;

public enum PowerEventKind
{
    Boot,
    Sleep,
    Wake,
    Shutdown
}

public readonly record struct PowerEvent(DateTime Time, PowerEventKind Kind);

public sealed record DayScreenTime(DateOnly Day, DateTime? FirstStart, DateTime? LastEnd, TimeSpan ScreenOn)
{
    /// <summary>Time from the first start of the day to the last end of the day, including breaks.</summary>
    public TimeSpan ActiveSpan => FirstStart.HasValue && LastEnd.HasValue ? LastEnd.Value - FirstStart.Value : TimeSpan.Zero;
}

/// <summary>
/// Turns power events (boot, sleep, wake, shutdown) into screen-on time. Screen-on runs from a boot or wake
/// until the next sleep or shutdown. An open period counts up to "now" and is never extended past it.
/// Pure logic: no Windows calls, so it can be tested directly.
/// </summary>
public static class PcUptime
{
    public static IReadOnlyList<(DateTime Start, DateTime End)> ScreenOnIntervals(IEnumerable<PowerEvent> events, DateTime now)
    {
        var result = new List<(DateTime, DateTime)>();
        DateTime? start = null;
        foreach (var e in events.OrderBy(e => e.Time))
        {
            if (e.Time > now) break;
            switch (e.Kind)
            {
                case PowerEventKind.Boot:
                    // A boot always begins a new session. If an earlier session never logged a shutdown
                    // (forced power-off, crash), its end is unknown, so it is dropped rather than
                    // stretched across the powered-off gap.
                    start = e.Time;
                    break;
                case PowerEventKind.Wake:
                    start ??= e.Time;
                    break;
                case PowerEventKind.Sleep:
                case PowerEventKind.Shutdown:
                    if (start.HasValue && e.Time > start.Value) result.Add((start.Value, e.Time));
                    start = null;
                    break;
            }
        }
        if (start.HasValue && now > start.Value) result.Add((start.Value, now));
        return result;
    }

    public static DayScreenTime ForDay(IEnumerable<PowerEvent> events, DateOnly day, DateTime now)
    {
        var dayStart = day.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        var clipped = new List<(DateTime Start, DateTime End)>();
        DateTime? startedToday = null;   // first real start that happened on this day
        DateTime? earliestClipped = null; // used only when the day began inside an earlier session
        foreach (var (s, e) in ScreenOnIntervals(events, now))
        {
            var cs = s < dayStart ? dayStart : s;
            var ce = e > dayEnd ? dayEnd : e;
            if (ce > cs)
            {
                clipped.Add((cs, ce));
                if (earliestClipped == null || cs < earliestClipped) earliestClipped = cs;
                if (s >= dayStart && (startedToday == null || s < startedToday)) startedToday = s;
            }
        }
        // "Started" means when the PC came on today (e.g. 5 PM), not when a session that began
        // yesterday and ran past midnight was started.
        DateTime? realFirst = startedToday ?? earliestClipped;
        if (clipped.Count == 0) return new DayScreenTime(day, null, null, TimeSpan.Zero);
        var total = TimeSpan.Zero;
        foreach (var (s, e) in clipped) total += e - s;
        return new DayScreenTime(day, realFirst, clipped.Max(c => c.End), total);
    }

    /// <summary>The seven days ending on <paramref name="lastDay"/>, oldest first.</summary>
    public static IReadOnlyList<DayScreenTime> Week(IEnumerable<PowerEvent> events, DateOnly lastDay, DateTime now)
    {
        var list = events.ToList();
        return Enumerable.Range(0, 7)
            .Select(i => ForDay(list, lastDay.AddDays(i - 6), now))
            .ToList();
    }

    /// <summary>Maps a System event log entry to a power event. Returns null for unrelated entries.</summary>
    public static PowerEventKind? KindFor(int eventId, string provider)
    {
        switch (eventId)
        {
            case 6005: return PowerEventKind.Boot;
            case 6006:
            case 6008:
            case 1074: return PowerEventKind.Shutdown;
        }
        if (string.Equals(provider, "Microsoft-Windows-Kernel-Power", StringComparison.OrdinalIgnoreCase))
        {
            if (eventId == 42) return PowerEventKind.Sleep;
            if (eventId == 1) return PowerEventKind.Wake;
        }
        if (string.Equals(provider, "Microsoft-Windows-Power-Troubleshooter", StringComparison.OrdinalIgnoreCase) && eventId == 1)
        {
            return PowerEventKind.Wake;
        }
        return null;
    }
}
