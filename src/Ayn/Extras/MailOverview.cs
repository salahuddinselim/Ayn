using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace WindowsBuddy.Extras;

/// <summary>
/// Inbox overview and agenda extraction from cached mail previews. Pure functions over
/// <see cref="MailSnapshot"/>, so the Mail tab and the voice assistant show the same summary and tests need no network.
/// </summary>
public static class MailOverview
{
    /// <summary>Words that suggest a message asks for something to be done or scheduled.</summary>
    private static readonly string[] AgendaWords =
    {
        "due", "deadline", "meeting", "agenda", "exam", "assignment", "submit", "submission",
        "interview", "reminder", "appointment", "action", "reply", "approve", "rsvp", "tomorrow", "today",
    };

    /// <summary>Unread count, the latest subjects and senders, and the agenda items. Empty mail gives a plain line.</summary>
    public static string Summarize(MailSnapshot snapshot, int maxLatest = 5)
    {
        if (snapshot == null) return "Mail is not synced yet.";
        var sb = new StringBuilder();
        sb.Append(snapshot.Unread).Append(snapshot.Unread == 1 ? " unread message." : " unread messages.");
        var latest = (snapshot.Latest ?? Array.Empty<MailPreview>()).Take(Math.Max(1, maxLatest)).ToList();
        if (latest.Count > 0)
        {
            sb.Append(" Latest: ");
            sb.Append(string.Join("; ", latest.Select(m => m.Subject + " from " + m.From)));
            sb.Append('.');
        }
        var agenda = ExtractAgenda(snapshot.Latest);
        if (agenda.Count > 0)
        {
            sb.Append(" Agenda: ");
            sb.Append(string.Join("; ", agenda));
            sb.Append('.');
        }
        if (snapshot.FromCache) sb.Append(" (cached)");
        return sb.ToString();
    }

    /// <summary>
    /// Subjects that look like something to do or attend. Read from the subject and the snippet, so a
    /// message about a "meeting" or a "due" date is kept. Returns each subject once, in mail order.
    /// </summary>
    public static IReadOnlyList<string> ExtractAgenda(IEnumerable<MailPreview> previews)
    {
        var result = new List<string>();
        if (previews == null) return result;
        foreach (var m in previews)
        {
            var haystack = ((m.Subject ?? "") + " " + (m.Snippet ?? "")).ToLowerInvariant();
            if (AgendaWords.Any(w => ContainsWord(haystack, w)))
            {
                var subject = string.IsNullOrWhiteSpace(m.Subject) ? "(no subject)" : m.Subject.Trim();
                if (!result.Contains(subject)) result.Add(subject);
            }
        }
        return result;
    }

    /// <summary>Whole-word match, so "due" does not match "issued".</summary>
    private static bool ContainsWord(string text, string word)
    {
        int index = 0;
        while ((index = text.IndexOf(word, index, StringComparison.Ordinal)) >= 0)
        {
            bool startOk = index == 0 || !char.IsLetterOrDigit(text[index - 1]);
            int end = index + word.Length;
            bool endOk = end >= text.Length || !char.IsLetterOrDigit(text[end]);
            if (startOk && endOk) return true;
            index = end;
        }
        return false;
    }
}
