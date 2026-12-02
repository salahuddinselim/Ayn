using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using WindowsBuddy.BuddyCapsule.Core;
using WindowsBuddy.Core;

namespace WindowsBuddy.Extras;

/// <summary>Pure rules for the Mail and Calendar alerts. Unit-tested.</summary>
public static class AlertRules
{
    /// <summary>Timed events (not all-day) that start within the next <paramref name="minutes"/> and were not alerted yet.</summary>
    public static IReadOnlyList<GoogleEvent> DueSoon(IEnumerable<GoogleEvent> events, DateTime now, ISet<string> alerted, int minutes = 10) =>
        events.Where(e => !e.AllDay && e.Start > now && e.Start <= now.AddMinutes(minutes) && !alerted.Contains(Key(e))).ToList();

    public static string Key(GoogleEvent e) => e.Title + "|" + e.Start.ToString("o");

    /// <summary>A new alert is due only when the unread count went up. The first reading never alerts.</summary>
    public static bool NewMail(int? previousUnread, int currentUnread) => previousUnread.HasValue && currentUnread > previousUnread.Value;
}

/// <summary>
/// Checks Google Calendar every 2 minutes for events that start within 10 minutes, and Gmail every 10 minutes for
/// new unread mail. Each event is announced once. Results are cached for the Mail tool's badge.
/// Runs only when Google is connected (or a calendar link is set for events).
/// </summary>
public sealed class MailCalendarAlerts
{
    public static readonly MailCalendarAlerts Instance = new();

    private readonly object _gate = new();
    private readonly HashSet<string> _alerted = new();
    private Timer _calendarTimer;
    private Timer _mailTimer;
    private int? _lastUnread;
    private GmailSummary _mail;

    /// <summary>Latest Gmail summary read by the alerts, or null when none was read yet.</summary>
    public GmailSummary Mail
    {
        get { lock (_gate) return _mail; }
    }

    public int Unread
    {
        get { lock (_gate) return _mail?.Unread ?? 0; }
    }

    public void Start()
    {
        if (_calendarTimer != null) return;
        _calendarTimer = new Timer(_ => _ = CheckCalendarAsync(), null, TimeSpan.FromSeconds(20), TimeSpan.FromMinutes(2));
        _mailTimer = new Timer(_ => _ = CheckMailAsync(), null, TimeSpan.FromSeconds(40), TimeSpan.FromMinutes(10));
    }

    public void Stop()
    {
        _calendarTimer?.Dispose();
        _mailTimer?.Dispose();
        _calendarTimer = null;
        _mailTimer = null;
    }

    /// <summary>Reads Gmail now (used by the Mail tool when it opens).</summary>
    public async Task RefreshMailAsync()
    {
        if (!GmailImapService.Instance.IsConfigured) return;
        try
        {
            var snapshot = await GmailImapService.Instance.SyncAsync(false);
            lock (_gate)
                _mail = new GmailSummary(snapshot.Unread,
                    snapshot.Latest.Select(m => new GmailPreview(m.From, m.Subject)).ToList());
        }
        catch (Exception ex)
        {
            TransactionLogger.Warn("Mail refresh failed: " + ex.Message);
        }
    }

    private async Task CheckMailAsync()
    {
        var cfg = AynExtrasService.Instance.Config;
        if (!WindowsBuddy.Services.PermissionStore.Current.PersonalIntegrations) return;
        if (!GmailImapService.Instance.IsConfigured && !cfg.GoogleConnected) return;
        try
        {
            var snapshot = await GmailImapService.Instance.SyncAsync(false);
            int? previous;
            lock (_gate)
            {
                previous = _lastUnread;
                _lastUnread = snapshot.Unread;
                _mail = new GmailSummary(snapshot.Unread,
                    snapshot.Latest.Select(m => new GmailPreview(m.From, m.Subject)).ToList());
            }
            if (AlertRules.NewMail(previous, snapshot.Unread))
            {
                var newest = snapshot.Latest.FirstOrDefault();
                var text = newest == null ? "You have new mail." : newest.Subject + " · from " + newest.From;
                ShowMailPill("Mail · " + snapshot.Unread + " unread", text);
            }
        }
        catch (Exception ex)
        {
            TransactionLogger.Warn("Mail check failed: " + ex.Message);
        }
    }

    private async Task CheckCalendarAsync()
    {
        var cfg = AynExtrasService.Instance.Config;
        if (!WindowsBuddy.Services.PermissionStore.Current.PersonalIntegrations) return;
        bool hasIcs = GoogleIcsCalendarService.Instance.IsConfigured || !string.IsNullOrWhiteSpace(cfg.CalendarIcsUrl);
        if (!cfg.GoogleConnected && !hasIcs) return;
        try
        {
            var now = DateTime.Now;
            var list = new List<CalendarOccurrence>();
            if (GoogleIcsCalendarService.Instance.IsConfigured)
            {
                var snapshot = await GoogleIcsCalendarService.Instance.SyncAsync(false);
                list = GoogleIcsCalendarService.Instance.Events(now, now.AddMinutes(11)).ToList();
            }
            else if (hasIcs)
            {
                var feed = CalendarFeed.FetchAsync(cfg.CalendarIcsUrl).GetAwaiter().GetResult();
                list = CalendarFeed.StartingWithin(feed, now, 10)
                    .Select(e => new CalendarOccurrence(e.Title, e.Start, e.End, e.AllDay, "")).ToList();
            }

            var due = new List<CalendarOccurrence>();
            lock (_gate)
            {
                foreach (var e in list)
                    if (CalendarReminderRules.ShouldFire(e, now, _alerted)) due.Add(e);
                if (_alerted.Count > 200) _alerted.Clear();
            }
            foreach (var e in due)
            {
                // Monochrome edge-light pulse plus a notch banner with Dismiss / Join · Details.
                // The pulse colour follows the theme's text ink, never an accent hue.
                CapsuleWindow.Instance?.PulseEdgeLight(
                    WindowsBuddy.BuddyCapsule.Theme.ThemeTokens.Text.Color);
                CapsuleWindow.ShowMeetingReminder("Starting soon",
                    e.Title + " at " + e.Start.ToString("h:mm tt") +
                    (string.IsNullOrWhiteSpace(e.Location) ? "" : " · " + e.Location), e.Url);
            }
        }
        catch (Exception ex)
        {
            TransactionLogger.Warn("Calendar check failed: " + ex.Message);
        }
    }

    /// <summary>New mail goes to the resting notch pill. Tapping it opens the Mail tab. A toast is the fallback only.</summary>
    private static void ShowMailPill(string title, string message)
    {
        var type = WindowsBuddy.BuddyCapsule.Activity.ActivityType.MailAlert;
        WindowsBuddy.BuddyCapsule.Activity.ReminderDelivery.Deliver(type, delegate
        {
            WindowsBuddy.BuddyCapsule.Activity.PillActivityArbiter.Instance.PublishNudge(
                "mail", type, title, message, AynNudgeRouting.GlyphFor(type), AynNudgeRouting.ToolFor(type), TimeSpan.FromSeconds(8));
        }, title, message, null, alwaysToast: false);
    }

    private static void Show(string title, string message)
    {
        var app = Application.Current;
        if (app == null) return;
        app.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() => CapsuleWindow.ShowToast(title, message)));
    }
}
