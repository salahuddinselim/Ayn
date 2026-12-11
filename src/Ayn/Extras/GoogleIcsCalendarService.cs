using System;
using System.Text;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using WindowsBuddy.Core;
using WindowsBuddy.Services;

namespace WindowsBuddy.Extras;

/// <summary>One expanded recurrence of a VEVENT, in the user's local time.</summary>
/// <param name="Url">Meet/details link from the VEVENT (or its description), used by the "Join / Details" action.</param>
public sealed record CalendarOccurrence(
    string Title, DateTime Start, DateTime? End, bool AllDay, string Location, string Url = "");

/// <summary>Persisted shape of calendar-cache.json.</summary>
public sealed record CalendarSnapshot(
    IReadOnlyList<CalendarOccurrence> Events, DateTimeOffset FetchedAt,
    bool FromCache = false, string Error = "");

/// <summary>Pure reminder rules; unit-tested without a network or a clock.</summary>
public static class CalendarReminderRules
{
    public const int LeadMinutes = 10;

    public static bool IsDue(DateTime start, DateTime now, int minutes = LeadMinutes) =>
        start > now && start <= now.AddMinutes(minutes);

    public static string Key(string title, DateTime start) =>
        title + "|" + start.ToString("o", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>One alert per event: true only for a due event that was not alerted before.</summary>
    public static bool ShouldFire(CalendarOccurrence e, DateTime now, ISet<string> alerted, int minutes = LeadMinutes)
    {
        if (!IsDue(e.Start, now, minutes)) return false;
        var key = Key(e.Title, e.Start);
        if (alerted.Contains(key)) return false;
        alerted.Add(key);
        return true;
    }
}

/// <summary>
/// Zero-OAuth Google Calendar. Reads the private "secret address in iCal format" URL from the
/// DPAPI vault, parses RFC 5545 with Ical.Net, expands recurrences across a local-time window,
/// and caches the result. No Google Cloud project, client ID or consent screen is involved.
/// </summary>
public sealed class GoogleIcsCalendarService
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };
    private static readonly ProductInfoHeaderValue UserAgent = new("Ayn", "1.1.2");
    private readonly HttpClient _http;
    private readonly CredentialVaultService _vault;
    private readonly string _cachePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CalendarSnapshot _snapshot;
    private Timer _timer;

    public static readonly GoogleIcsCalendarService Instance = new(CredentialVaultService.ForUser,
        Path.Combine(AppPaths.DataDir, "calendar-cache.json"), 15);

    public GoogleIcsCalendarService(CredentialVaultService vault, string cachePath, int timeoutSeconds = 15)
    {
        _vault = vault ?? throw new ArgumentNullException(nameof(vault));
        _cachePath = cachePath;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
        _http.DefaultRequestHeaders.UserAgent.Add(UserAgent);
    }

    /// <summary>Replaceable in tests so cache/offline behaviour needs no network.</summary>
    public Func<CancellationToken, Task<CalendarSnapshot>> LiveFetcher { get; set; }

    /// <summary>Raised after a successful live fetch has been cached. The Calendar tool uses it to redraw.</summary>
    public event Action Synced;

    public bool IsConfigured => _vault.Data.HasCalendar;

    public CalendarSnapshot Cached
    {
        get
        {
            if (_snapshot != null) return _snapshot;
            try
            {
                if (File.Exists(_cachePath))
                {
                    // Event titles, places and links are private: the cache is DPAPI-encrypted, as the mail cache is.
                    var (bytes, wasPlainText) = ProtectedFile.ReadAllBytes(_cachePath);
                    _snapshot = JsonSerializer.Deserialize<CalendarSnapshot>(Encoding.UTF8.GetString(bytes), Json);
                    // An older version wrote this cache as plain JSON. Encrypt it now, once.
                    if (wasPlainText && _snapshot != null) ProtectedFile.WriteAllBytes(_cachePath, bytes);
                }
            }
            catch { }
            return _snapshot ?? new CalendarSnapshot(Array.Empty<CalendarOccurrence>(), DateTimeOffset.MinValue, true);
        }
    }

    public void Start()
    {
        if (_timer != null) return;
        _timer = new Timer(async _ => await PollAsync(), null,
            TimeSpan.FromSeconds(45), TimeSpan.FromMinutes(5));
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private async Task PollAsync()
    {
        if (!PermissionStore.Current.PersonalIntegrations || !IsConfigured) return;
        try { await SyncAsync(true); }
        catch (Exception ex) { TransactionLogger.Warn("Calendar poll: " + ex.Message); }
    }

    public async Task<CalendarSnapshot> SyncAsync(bool force = false, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (!force && !IsConfigured) return Cached;
            try
            {
                var live = await (LiveFetcher ?? FetchLiveAsync)(ct);
                _snapshot = live;
                SaveCache(live);
                try { Synced?.Invoke(); }
                catch (Exception ex) { TransactionLogger.Warn("Calendar sync listener failed: " + ex.Message); }
                return live;
            }
            catch (Exception ex)
            {
                TransactionLogger.Warn("Calendar sync fell back to cache: " + ex.Message);
                var cached = Cached;
                return cached with { FromCache = true, Error = SafeMessage(ex) };
            }
        }
        finally { _gate.Release(); }
    }

    public Task<CalendarSnapshot> SyncNowAsync(CancellationToken ct = default) => SyncAsync(true, ct);

    /// <summary>Events in a local-time window, taken from the cache (never a network call).</summary>
    public IReadOnlyList<CalendarOccurrence> Events(DateTime fromLocal, DateTime toLocal)
    {
        // A disconnected calendar must not keep showing its old cache.
        if (!IsConfigured) return Array.Empty<CalendarOccurrence>();
        var events = Cached.Events ?? Array.Empty<CalendarOccurrence>();
        return events.Where(e => e.Start < toLocal && (e.End ?? e.Start.AddHours(1)) > fromLocal)
            .OrderBy(e => e.Start).ToList();
    }

    public IReadOnlyList<CalendarOccurrence> Today(DateTime now) => Events(now.Date, now.Date.AddDays(1));

    public IReadOnlyList<CalendarOccurrence> Upcoming(int days, DateTime now) =>
        Events(now.Date, now.Date.AddDays(Math.Max(1, days)));

    private async Task<CalendarSnapshot> FetchLiveAsync(CancellationToken ct)
    {
        var url = _vault.Data.CalendarIcsUrl;
        if (string.IsNullOrWhiteSpace(url)) throw new InvalidOperationException("No calendar address is configured.");
        using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        var ics = await CalendarFeed.ReadCappedAsync(response, ct);
        var events = Parse(ics, DateTime.Now.Date, DateTime.Now.Date.AddDays(7));
        return new CalendarSnapshot(events, DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// Parses the feed and expands RRULE recurrences. Kept public and deterministic so the unit
    /// tests can feed a small .ics string with a daily event.
    /// </summary>
    public static List<CalendarOccurrence> Parse(string ics, DateTime fromLocal, DateTime toLocal)
    {
        var result = new List<CalendarOccurrence>();
        if (string.IsNullOrWhiteSpace(ics)) return result;
        var calendar = Calendar.Load(ics);
        var from = new CalDateTime(DateTime.SpecifyKind(fromLocal, DateTimeKind.Unspecified));
        var options = new EvaluationOptions();
        var limit = DateTime.SpecifyKind(toLocal, DateTimeKind.Unspecified);
        foreach (var occurrence in calendar.GetOccurrences(from, options))
        {
            var start = ToLocal(occurrence.Period.StartTime);
            if (start > limit) break;
            if (result.Count >= 500) break;
            var endValue = occurrence.Period.EffectiveEndTime ?? occurrence.Period.EndTime;
            DateTime? end = endValue == null ? null : ToLocal(endValue);
            var source = occurrence.Source as Ical.Net.CalendarComponents.CalendarEvent;
            result.Add(new CalendarOccurrence(
                string.IsNullOrWhiteSpace(source?.Summary) ? "(no title)" : source.Summary,
                start, end, source?.IsAllDay ?? false, source?.Location ?? "", MeetingUrl(source)));
        }
        return result.OrderBy(e => e.Start).ToList();
    }

    /// <summary>
    /// Google puts the Meet link in the event description rather than the URL field. Prefer an
    /// explicit URL, then pick the first Google Meet/Calendar link out of the description.
    /// </summary>
    private static string MeetingUrl(Ical.Net.CalendarComponents.CalendarEvent source)
    {
        var explicitUrl = source?.Url?.ToString();
        if (!string.IsNullOrWhiteSpace(explicitUrl)) return explicitUrl.Trim();

        var description = source?.Description;
        if (string.IsNullOrWhiteSpace(description)) return "";
        var match = System.Text.RegularExpressions.Regex.Match(description,
            @"https?://(?:meet\.google\.com|calendar\.google\.com|www\.google\.com/calendar)[^\s<>]+",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success ? match.Value.TrimEnd('.', ',', ')', ']', '>') : "";
    }

    private static DateTime ToLocal(CalDateTime value)
    {
        var dt = value.Value;
        if (dt.Kind == DateTimeKind.Utc || value.IsUtc) return DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime();
        return dt;
    }

    /// <summary>Never log the secret token embedded in the URL.</summary>
    public static string MaskUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        var marker = "/private-";
        var index = url.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index >= 0) return url.Substring(0, index + marker.Length) + "***";
        return new Uri(url).GetLeftPart(UriPartial.Authority) + "/…";
    }

    private void SaveCache(CalendarSnapshot snapshot)
    {
        try
        {
            var directory = Path.GetDirectoryName(_cachePath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            ProtectedFile.WriteAllBytes(_cachePath, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot, Json)));
        }
        catch (Exception ex) { TransactionLogger.Warn("Calendar cache write failed: " + ex.Message); }
    }

    private static string SafeMessage(Exception ex)
    {
        var text = ex.Message;
        return text.Length > 180 ? text.Substring(0, 180) + "…" : text;
    }
}
