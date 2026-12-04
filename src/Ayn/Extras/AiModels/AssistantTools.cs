using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ayn.Agent;
using WindowsBuddy.Tools.Personal;
using WindowsBuddy.Tools.ScreenTime;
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
    NextSalat,
    Weather,
    ScreenTime,
    EmailAgenda,
}

/// <summary>
/// Decides which tool a spoken request needs. Whole-word keyword rules in English and Bengali. A general question
/// ("what is an email", "how to do a push-up") goes to the chat model, even when it names a tool's subject,
/// unless it asks about the user's own data ("my", "today", "unread"). Pure logic, so it is unit-tested.
/// </summary>
public static class AssistantRouter
{
    private static readonly string[] MailWords = { "mail", "mails", "email", "emails", "e-mail", "inbox", "mailbox", "unread", "ইমেইল", "ইমেল", "মেইল" };
    private static readonly string[] CalendarWords = { "calendar", "meeting", "meetings", "schedule", "event", "events", "ক্যালেন্ডার", "মিটিং", "সময়সূচি" };
    private static readonly string[] TaskWords = { "task", "tasks", "todo", "to-do", "টাস্ক" };
    private static readonly string[] BriefingWords = { "briefing", "brief me", "ব্রিফিং", "আজকের" };
    private static readonly string[] SummarizeWords = { "summarize", "summarise", "summary", "সারাংশ" };
    private static readonly string[] AgendaWords = { "agenda", "notes", "action items" };
    private static readonly string[] SalatWords = { "salat", "salah", "prayer", "prayers", "namaz", "সালাত", "নামাজ" };
    private static readonly string[] WeatherWords = { "weather", "আবহাওয়া" };
    private static readonly string[] ScreenTimeWords = { "screen time", "screentime", "স্ক্রিন টাইম" };
    private static readonly string[] AddTaskPrefixes =
    {
        "add task ", "add todo ", "add to-do ", "new task ",
        // Banglish: "kaj add dudh kino", "task add dudh kino", "add kaj dudh kino".
        "task add ", "todo add ", "kaj add ", "add kaj ",
    };

    /// <summary>Words that show the question is about the user's own data, not a general question.</summary>
    private static readonly Regex PersonalCue = new(
        @"(?<![\p{L}\p{M}])(my|mine|me|i have|do i|am i|i'm|i am|for me|today|tonight|tomorrow|now|unread|inbox|latest|this week)(?![\p{L}\p{M}])|আমার",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Questions that ask for knowledge or help in general, the kind the chat model answers.</summary>
    private static readonly Regex GeneralQuestion = new(
        @"^\s*(what is|what's|what are|what was|who is|who was|who are|where is|when was|how do|how does|how to|how can|why|explain|define|tell me about|write|translate|difference between|give me an example)(?![\p{L}\p{M}])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Tools that read the user's own data. A general question is never sent to one of these.</summary>
    private static readonly AssistantIntent[] PersonalDataTools =
    {
        AssistantIntent.UnreadMail, AssistantIntent.SummarizeInbox, AssistantIntent.EmailAgenda,
        AssistantIntent.TodayEvents, AssistantIntent.OpenTasks, AssistantIntent.MorningBriefing, AssistantIntent.ScreenTime,
    };

    /// <summary>
    /// Chooses a tool in English, Bangla script or Banglish. Banglish keywords are canonicalised first
    /// ("kalendar ki ace" → "calendar what ace", "kaj add …" → "add task …"), then the existing
    /// keyword rules apply. The original text is still what the tools and the chat model receive.
    /// </summary>
    public static AssistantIntent Route(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return AssistantIntent.Chat;
        var lower = BanglishNormalizer.NormalizeForRouting(text);
        if (AddTaskPrefixes.Any(p => lower.StartsWith(p, StringComparison.Ordinal))) return AssistantIntent.AddTask;

        var intent = RouteByKeyword(lower);
        if (PersonalDataTools.Contains(intent) && IsGeneralQuestion(lower)) return AssistantIntent.Chat;
        return intent;
    }

    /// <summary>A question that asks for general knowledge or help, and does not refer to the user's own data.</summary>
    public static bool IsGeneralQuestion(string text)
    {
        var lower = (text ?? "").Trim().ToLowerInvariant();
        return GeneralQuestion.IsMatch(lower) && !PersonalCue.IsMatch(lower);
    }

    private static AssistantIntent RouteByKeyword(string lower)
    {
        if (Has(lower, BriefingWords)) return AssistantIntent.MorningBriefing;
        if (Has(lower, SummarizeWords) && Has(lower, MailWords)) return AssistantIntent.SummarizeInbox;
        if (Has(lower, AgendaWords) && Has(lower, MailWords)) return AssistantIntent.EmailAgenda;
        if (Has(lower, MailWords)) return AssistantIntent.UnreadMail;
        if (Has(lower, CalendarWords)) return AssistantIntent.TodayEvents;
        if (Has(lower, TaskWords)) return AssistantIntent.OpenTasks;
        if (Has(lower, SalatWords)) return AssistantIntent.NextSalat;
        if (Has(lower, WeatherWords)) return AssistantIntent.Weather;
        if (Has(lower, ScreenTimeWords)) return AssistantIntent.ScreenTime;
        return AssistantIntent.Chat;
    }

    /// <summary>True when one of the words occurs as a whole word (Bengali letters and vowel signs count as part of a word).</summary>
    private static bool Has(string lower, string[] words) =>
        words.Any(w => Regex.IsMatch(lower, @"(?<![\p{L}\p{M}])" + Regex.Escape(w) + @"(?![\p{L}\p{M}])", RegexOptions.CultureInvariant));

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
                return await SummarizeInboxAsync(ct, RecentMailCount(text));
            case AssistantIntent.TodayEvents:
                return await TodayEventsAsync(ct);
            case AssistantIntent.OpenTasks:
                return OpenTasks();
            case AssistantIntent.AddTask:
                return AddTask(AssistantRouter.TaskTitle(text));
            case AssistantIntent.MorningBriefing:
                return await MorningBriefingAsync(ct);
            case AssistantIntent.EmailAgenda:
                return await EmailAgendaAsync(ct);
            case AssistantIntent.NextSalat:
                return NextSalat(AynExtrasService.Instance.TodayPrayers(), DateTime.Now);
            case AssistantIntent.Weather:
                return WeatherSummary(WeatherService.Existing?.Current);
            case AssistantIntent.ScreenTime:
                return ScreenTimeSummary();
            default:
                throw new InvalidOperationException("Chat is answered by the model, not by a tool.");
        }
    }

    public static async Task<string> UnreadMailAsync(int limit = 5, CancellationToken ct = default)
    {
        if (!GmailImapService.Instance.IsConfigured)
            return GmailStatusText.NotConnected;
        var snapshot = await GmailImapService.Instance.SyncAsync(force: false, ct: ct);
        var latest = snapshot.Latest.Take(Math.Max(1, limit)).ToList();
        if (latest.Count == 0) return "No unread mail.";
        var sb = new StringBuilder();
        sb.Append(snapshot.Unread).Append(" unread. Latest: ");
        sb.Append(string.Join("; ", latest.Select(m => m.Subject + " from " + m.From)));
        if (snapshot.FromCache) sb.Append(" (cached)");
        return sb.ToString();
    }

    /// <summary>The inbox briefing: unread count, what needs you (with deadlines), security notices, and what can wait.</summary>
    private static readonly System.Text.RegularExpressions.Regex RecentCountPattern = new(
        @"\b(?:last|latest|recent|past)\s+(\d{1,2})\b|\b(\d{1,2})\s+(?:latest|recent|last|new|unread)?\s*(?:emails?|mails?|messages?)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>How many recent emails the request asks for: "last 10 emails" → 10. Defaults to 10 when no number is given.</summary>
    public static int RecentMailCount(string text)
    {
        var m = RecentCountPattern.Match(text ?? "");
        if (!m.Success) return 10;
        var digits = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
        return int.TryParse(digits, out var n) ? Math.Clamp(n, 1, 25) : 10;
    }

    public static async Task<string> SummarizeInboxAsync(CancellationToken ct = default, int count = 10)
    {
        if (!GmailImapService.Instance.IsConfigured)
            return GmailStatusText.NotConnected;
        var snapshot = await GmailImapService.Instance.SyncAsync(force: false, ct: ct);
        var briefing = MailBriefing.BuildRecent(snapshot, count);
        return snapshot.FromCache ? briefing + "\nThis is cached mail; the live sync failed." : briefing;
    }

    /// <summary>Days ahead that the calendar question covers. Events such as 5 Dec must not be missed.</summary>
    public const int CalendarHorizonDays = 14;

    /// <summary>Today and the next <see cref="CalendarHorizonDays"/> days. Non-today events carry their date.</summary>
    public static async Task<string> TodayEventsAsync(CancellationToken ct = default)
    {
        if (!GoogleIcsCalendarService.Instance.IsConfigured)
            return "Add your private calendar address in Settings → Google Calendar.";
        var snapshot = await GoogleIcsCalendarService.Instance.SyncAsync(false, ct);
        var now = DateTime.Now;
        var events = GoogleIcsCalendarService.Instance.Upcoming(CalendarHorizonDays, now);
        return CalendarHorizonSummary(events, now, CalendarHorizonDays, snapshot.FromCache);
    }

    /// <summary>
    /// The spoken calendar answer: today first, then later days with their date. Pure, so the 14-day
    /// horizon is unit-tested without the feed.
    /// </summary>
    public static string CalendarHorizonSummary(IReadOnlyList<CalendarOccurrence> events, DateTime now, int days, bool cached)
    {
        var today = now.Date;
        var list = (events ?? Array.Empty<CalendarOccurrence>())
            .Where(e => e.Start.Date >= today && e.Start.Date < today.AddDays(Math.Max(1, days)))
            .OrderBy(e => e.Start)
            .ToList();
        if (list.Count == 0)
            return "Nothing scheduled in the next " + days + " days." + (cached ? " (cached)" : "");

        var todayItems = list.Where(e => e.Start.Date == today).ToList();
        var later = list.Where(e => e.Start.Date != today).ToList();
        var parts = new List<string>();
        if (todayItems.Count > 0) parts.Add("Today: " + string.Join("; ", todayItems.Select(Describe)));
        else parts.Add("Today: nothing scheduled");
        if (later.Count > 0) parts.Add("Coming up: " + string.Join("; ", later.Select(e => e.Start.ToString("ddd d MMM", CultureInfo.InvariantCulture) + " " + Describe(e))));
        return string.Join(". ", parts) + (cached ? " (cached)" : "");
    }

    private static string Describe(CalendarOccurrence e) =>
        (e.AllDay ? "all day" : e.Start.ToString("h:mm tt", CultureInfo.InvariantCulture)) + " " + e.Title
        + (string.IsNullOrWhiteSpace(e.Location) ? "" : " at " + e.Location);

    /// <summary>Recent unread mail, the latest subjects and senders, and the agenda items found in them.</summary>
    public static async Task<string> EmailAgendaAsync(CancellationToken ct = default)
    {
        if (!GmailImapService.Instance.IsConfigured)
            return GmailStatusText.NotConnected;
        var snapshot = await GmailImapService.Instance.SyncAsync(force: false, ct: ct);
        return MailBriefing.Build(snapshot);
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

    /// <summary>The next prayer after <paramref name="now"/>, or a plain "none left today" line.</summary>
    public static string NextSalat(IEnumerable<AynPrayerTime> prayers, DateTime now)
    {
        var next = prayers.Where(p => p.Time > now).OrderBy(p => p.Time).FirstOrDefault();
        return next is null
            ? "No prayer left today."
            : "Next Salat: " + next.Name + " at " + next.Time.ToString("h:mm tt");
    }

    public static string WeatherSummary(WindowsBuddy.Tools.Weather.WeatherData weather)
    {
        if (weather == null || !weather.IsConfigured || weather.IsOffline)
            return "Weather is not available right now.";
        return "Weather: " + Math.Round(weather.Temperature) + "°C, " + weather.Condition + " in " + weather.City + ".";
    }

    public static string ScreenTimeSummary()
    {
        var total = ScreenTimeService.Instance.TodayTotalFormatted;
        return string.IsNullOrWhiteSpace(total) ? "No screen time recorded today." : "Screen time today: " + total + ".";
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
