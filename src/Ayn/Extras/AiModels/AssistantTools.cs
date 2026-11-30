using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WindowsBuddy.Tools.Personal;
using WindowsBuddy.Tools.Weather;

namespace WindowsBuddy.Extras.AiModels;

public enum AssistantIntent
{
    Chat,
    UnreadMail,
    TodayEvents,
    OpenTasks,
    AddTask,
    SummarizeInbox,
    MorningBriefing,
}

/// <summary>
/// Decides which tool a spoken request needs. Simple keyword rules in English and Bengali;
/// anything else goes to the chat model. Pure logic, so it is unit-tested.
/// </summary>
public static class AssistantRouter
{
    private static readonly string[] MailWords = { "mail", "email", "e-mail", "inbox", "unread", "ইমেইল", "ইমেল", "মেইল" };
    private static readonly string[] CalendarWords = { "calendar", "meeting", "schedule", "event", "ক্যালেন্ডার", "মিটিং", "সময়সূচি" };
    private static readonly string[] TaskWords = { "task", "todo", "to-do", "to do", "টাস্ক", "কাজ" };
    private static readonly string[] BriefingWords = { "briefing", "morning", "daily", "overview", "ব্রিফিং", "সকাল", "আজকের" };
    private static readonly string[] SummarizeWords = { "summarize", "summary", "brief me", "সারাংশ" };
    private static readonly string[] AddTaskPrefixes = { "add task ", "add todo ", "add to-do ", "new task " };

    public static AssistantIntent Route(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return AssistantIntent.Chat;
        var lower = text.Trim().ToLowerInvariant();
        if (BriefingWords.Any(w => lower.Contains(w))) return AssistantIntent.MorningBriefing;
        if (AddTaskPrefixes.Any(p => lower.StartsWith(p, StringComparison.Ordinal))) return AssistantIntent.AddTask;
        if (SummarizeWords.Any(w => lower.Contains(w)) && MailWords.Any(w => lower.Contains(w)))
            return AssistantIntent.SummarizeInbox;
        if (MailWords.Any(w => lower.Contains(w))) return AssistantIntent.UnreadMail;
        if (CalendarWords.Any(w => lower.Contains(w))) return AssistantIntent.TodayEvents;
        if (TaskWords.Any(w => lower.Contains(w))) return AssistantIntent.OpenTasks;
        return AssistantIntent.Chat;
    }

    /// <summary>The task text after "add task ...", or null.</summary>
    public static string TaskTitle(string text)
    {
        var trimmed = text.Trim();
        var lower = trimmed.ToLowerInvariant();
        var prefix = AddTaskPrefixes.FirstOrDefault(p => lower.StartsWith(p, StringComparison.Ordinal));
        return prefix == null ? null : trimmed.Substring(prefix.Length).Trim();
    }
}

/// <summary>
/// Grounded tools over the user's real local data. Mail and calendar come from the zero-OAuth
/// services (IMAP app password and private iCal URL); nothing here needs a cloud account.
/// </summary>
public static class AssistantTools
{
    public static async Task<string> RunAsync(AssistantIntent intent, string text, CancellationToken ct = default)
    {
        switch (intent)
        {
            case AssistantIntent.UnreadMail:
                return await UnreadMailAsync(ct: ct);
            case AssistantIntent.SummarizeInbox:
                return await SummarizeInboxAsync(ct);
            case AssistantIntent.TodayEvents:
                return await TodayEventsAsync(ct);
            case AssistantIntent.OpenTasks:
                return OpenTasks();
            case AssistantIntent.AddTask:
                return AddTask(AssistantRouter.TaskTitle(text));
            case AssistantIntent.MorningBriefing:
                return await MorningBriefingAsync(ct);
            default:
                throw new InvalidOperationException("Chat is answered by the model, not by a tool.");
        }
    }

    public static async Task<string> UnreadMailAsync(int limit = 5, CancellationToken ct = default)
    {
        if (!GmailImapService.Instance.IsConfigured)
            return "Gmail is not connected. Add your address and App Password in Settings → Mail.";
        var snapshot = await GmailImapService.Instance.SyncAsync(force: false, ct: ct);
        var latest = snapshot.Latest.Take(Math.Max(1, limit)).ToList();
        if (latest.Count == 0) return "No unread mail.";
        var sb = new StringBuilder();
        sb.Append(snapshot.Unread).Append(" unread. Latest: ");
        sb.Append(string.Join("; ", latest.Select(m => m.Subject + " from " + m.From)));
        if (snapshot.FromCache) sb.Append(" (cached)");
        return sb.ToString();
    }

    /// <summary>Concise bulleted briefing with an action line for messages that look actionable.</summary>
    public static async Task<string> SummarizeInboxAsync(CancellationToken ct = default)
    {
        if (!GmailImapService.Instance.IsConfigured)
            return "• Gmail is not connected yet — add your App Password in Settings → Mail.";
        var snapshot = await GmailImapService.Instance.SyncAsync(force: false, ct: ct);
        var unread = snapshot.Latest.Where(m => m.IsUnread).Take(10).ToList();
        if (unread.Count == 0) return "• No unread mail.";
        var lines = new List<string> { "• " + snapshot.Unread + " unread messages:" };
        foreach (var m in unread)
        {
            lines.Add("• " + m.Subject + " — " + m.From);
            var snippet = (m.Snippet ?? "").Trim();
            if (snippet.Length > 0) lines.Add("  " + (snippet.Length > 160 ? snippet.Substring(0, 160) + "…" : snippet));
            if (LooksActionable(m.Subject)) lines.Add("  Action needed: " + m.Subject);
        }
        if (snapshot.FromCache) lines.Add("• Showing cached mail; live sync failed.");
        return string.Join("\n", lines);
    }

    public static async Task<string> TodayEventsAsync(CancellationToken ct = default)
    {
        if (!GoogleIcsCalendarService.Instance.IsConfigured)
            return "Add your private calendar address in Settings → Google Calendar.";
        var snapshot = await GoogleIcsCalendarService.Instance.SyncAsync(false, ct);
        var events = GoogleIcsCalendarService.Instance.Today(DateTime.Now);
        return FormatEvents("Today", events, snapshot.FromCache);
    }

    public static async Task<string> UpcomingEventsAsync(int days = 7, CancellationToken ct = default)
    {
        if (!GoogleIcsCalendarService.Instance.IsConfigured)
            return "Add your private calendar address in Settings → Google Calendar.";
        var snapshot = await GoogleIcsCalendarService.Instance.SyncAsync(false, ct);
        var events = GoogleIcsCalendarService.Instance.Upcoming(Math.Max(1, days), DateTime.Now);
        return FormatEvents("Next " + Math.Max(1, days) + " days", events.Take(20).ToList(), snapshot.FromCache);
    }

    /// <summary>Calendar + unread mail + open tasks + next Salat + weather, in one spoken card.</summary>
    public static async Task<string> MorningBriefingAsync(CancellationToken ct = default)
    {
        var lines = new List<string> { "Good morning. Here is your briefing." };

        if (GoogleIcsCalendarService.Instance.IsConfigured)
        {
            await GoogleIcsCalendarService.Instance.SyncAsync(false, ct);
            var events = GoogleIcsCalendarService.Instance.Today(DateTime.Now);
            lines.Add("Calendar: " + (events.Count == 0 ? "nothing scheduled today."
                : string.Join("; ", events.Take(5).Select(e => (e.AllDay ? "all day" : e.Start.ToString("h:mm tt")) + " " + e.Title))));
        }
        else lines.Add("Calendar: not connected.");

        lines.Add(await UnreadMailAsync(3, ct));
        lines.Add(OpenTasks());

        var next = AynExtrasService.Instance.TodayPrayers()
            .Where(p => p.Time > DateTime.Now).OrderBy(p => p.Time).FirstOrDefault();
        lines.Add(next is null ? "Salat: no prayer left today." : "Next Salat: " + next.Name + " at " + next.Time.ToString("h:mm tt"));

        var weather = WeatherService.Existing?.Current;
        lines.Add(weather != null && weather.IsConfigured && !weather.IsOffline
            ? "Weather: " + Math.Round(weather.Temperature) + "°C, " + weather.Condition + " in " + weather.City + "."
            : "Weather: not available right now.");
        return string.Join("\n", lines);
    }

    private static string FormatEvents(string heading, IReadOnlyList<CalendarOccurrence> events, bool cached)
    {
        if (events.Count == 0) return heading + ": nothing scheduled.";
        var items = events.Select(e => (e.AllDay ? "all day" : e.Start.ToString("h:mm tt")) + " " + e.Title
            + (string.IsNullOrWhiteSpace(e.Location) ? "" : " at " + e.Location));
        return heading + ": " + string.Join("; ", items) + (cached ? " (cached)" : "");
    }

    private static bool LooksActionable(string subject)
    {
        if (string.IsNullOrWhiteSpace(subject)) return false;
        string[] words = { "action", "reply", "urgent", "deadline", "approve", "review", "invite", "rsvp", "follow up", "due" };
        return words.Any(w => subject.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    public static string OpenTasks()
    {
        var open = TodoStore.Load().Where(i => !i.Done).Select(i => i.Text).ToList();
        return open.Count == 0 ? "No open tasks." : "Open tasks: " + string.Join("; ", open);
    }

    public static string AddTask(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return "Say the task after 'add task'.";
        var items = TodoStore.Load();
        items.Add(new TodoItem { Text = title, CreatedAt = DateTime.Now });
        TodoStore.Save(items);
        return "Added: " + title;
    }
}
