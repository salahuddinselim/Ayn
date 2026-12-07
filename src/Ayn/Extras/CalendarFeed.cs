using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace WindowsBuddy.Extras;

/// <summary>One calendar event parsed from an iCalendar (.ics) feed.</summary>
public sealed record CalendarEvent(string Title, DateTime Start, DateTime? End, bool AllDay);

/// <summary>
/// Reads a private iCal URL (for example Google Calendar's "Secret address in iCal format").
/// No OAuth app registration is needed. Times are converted to local time.
/// </summary>
public static class CalendarFeed
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public static async Task<List<CalendarEvent>> FetchAsync(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return new List<CalendarEvent>();
        var address = url.Trim();
        // The address is a bearer secret, so it is never sent over plain http.
        if (!address.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The calendar address must be an https:// URL.", nameof(url));
        using var response = await Http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        return Parse(await ReadCappedAsync(response, System.Threading.CancellationToken.None));
    }

    /// <summary>Largest feed read, the same limit as the calendar subscriptions (8 MB).</summary>
    public const int MaxFeedBytes = 8 * 1024 * 1024;

    /// <summary>Reads a feed body as UTF-8, failing once it grows past <see cref="MaxFeedBytes"/>.</summary>
    public static async Task<string> ReadCappedAsync(HttpResponseMessage response, System.Threading.CancellationToken ct)
    {
        if (response.Content.Headers.ContentLength > MaxFeedBytes)
            throw new System.IO.InvalidDataException("The calendar feed is too large.");
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new System.IO.MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxFeedBytes)
                throw new System.IO.InvalidDataException("The calendar feed is too large.");
            buffer.Write(chunk, 0, read);
        }
        return System.Text.Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    /// <summary>Parses VEVENT blocks. Handles folded lines, escaped text, UTC (Z) times, and all-day dates.</summary>
    public static List<CalendarEvent> Parse(string ics)
    {
        var result = new List<CalendarEvent>();
        if (string.IsNullOrEmpty(ics)) return result;

        // RFC 5545 unfolding: a line starting with space or tab continues the previous line.
        var raw = ics.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        var lines = new List<string>();
        foreach (var line in raw)
        {
            if ((line.StartsWith(" ") || line.StartsWith("\t")) && lines.Count > 0)
                lines[^1] += line.Substring(1);
            else
                lines.Add(line);
        }

        Dictionary<string, string> current = null;
        foreach (var line in lines)
        {
            if (line == "BEGIN:VEVENT") { current = new Dictionary<string, string>(); continue; }
            if (line == "END:VEVENT")
            {
                if (current != null && TryBuild(current, out var ev)) result.Add(ev);
                current = null;
                continue;
            }
            if (current == null) continue;

            int colon = line.IndexOf(':');
            if (colon <= 0) continue;
            // Keep the property name with its parameters (e.g. DTSTART;TZID=...), drop the parameters.
            var name = line.Substring(0, colon);
            var value = line.Substring(colon + 1);
            var baseName = name.Split(';')[0].ToUpperInvariant();
            if (baseName == "DTSTART" || baseName == "DTEND")
                current[baseName] = name.Contains("VALUE=DATE", StringComparison.OrdinalIgnoreCase) ? "DATE:" + value : value;
            else if (baseName == "SUMMARY")
                current["SUMMARY"] = Unescape(value);
        }
        return result.OrderBy(e => e.Start).ToList();
    }

    private static bool TryBuild(Dictionary<string, string> p, out CalendarEvent ev)
    {
        ev = null;
        if (!p.TryGetValue("DTSTART", out var startRaw)) return false;
        if (!TryParseDate(startRaw, out var start, out bool allDay)) return false;
        DateTime? end = null;
        if (p.TryGetValue("DTEND", out var endRaw) && TryParseDate(endRaw, out var e, out _)) end = e;
        p.TryGetValue("SUMMARY", out var title);
        ev = new CalendarEvent(string.IsNullOrWhiteSpace(title) ? "(no title)" : title, start, end, allDay);
        return true;
    }

    private static bool TryParseDate(string raw, out DateTime local, out bool allDay)
    {
        local = default;
        allDay = false;
        var value = raw;
        if (value.StartsWith("DATE:", StringComparison.OrdinalIgnoreCase))
        {
            allDay = true;
            value = value.Substring(5);
            if (!DateTime.TryParseExact(value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return false;
            local = d;
            return true;
        }
        bool utc = value.EndsWith("Z", StringComparison.OrdinalIgnoreCase);
        var core = utc ? value.Substring(0, value.Length - 1) : value;
        if (!DateTime.TryParseExact(core, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)) return false;
        local = utc ? DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime() : dt;
        return true;
    }

    private static string Unescape(string s) =>
        s.Replace("\\n", " ").Replace("\\N", " ").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\");

    /// <summary>Events that overlap the given local day, sorted by start time.</summary>
    public static IEnumerable<CalendarEvent> ForDay(IEnumerable<CalendarEvent> events, DateTime day)
    {
        var start = day.Date;
        var end = start.AddDays(1);
        return events.Where(e => e.Start < end && (e.End ?? e.Start.AddHours(1)) > start).OrderBy(e => e.Start);
    }

    /// <summary>Events starting in the next <paramref name="minutes"/> minutes (for 10-minute pre-meeting alerts).</summary>
    public static IEnumerable<CalendarEvent> StartingWithin(IEnumerable<CalendarEvent> events, DateTime now, int minutes) =>
        events.Where(e => !e.AllDay && e.Start > now && e.Start <= now.AddMinutes(minutes));
}
