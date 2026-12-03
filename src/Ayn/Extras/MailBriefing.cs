using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WindowsBuddy.Extras;

/// <summary>
/// A short briefing of the inbox, the way a person would give it: how many are unread, which mail needs you
/// (who, what, and by when), which security notices to check, and what can wait. Pure text from the cached
/// previews, so it is the same in the chat and when spoken, and nothing leaves the PC.
/// </summary>
public static class MailBriefing
{
    /// <summary>A deadline phrase such as "by Friday", "due tomorrow" or "before 5 Dec".</summary>
    private static readonly Regex DeadlinePhrase = new(
        @"\b(?:due|by|before|until|deadline(?: is)?)\s+(today|tonight|tomorrow|monday|tuesday|wednesday|thursday|friday|saturday|sunday|" +
        @"\d{1,2}(?:st|nd|rd|th)?\s+(?:jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*|" +
        @"(?:jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\s+\d{1,2})\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string Build(MailSnapshot snapshot, int maxActions = 3)
    {
        if (snapshot == null) return "Mail is not synced yet.";

        var digest = MailDigestBuilder.Build(snapshot, maxAgenda: 0, maxMessages: 500);
        if (digest.Unread == 0) return "No unread mail.";

        var lines = new List<string>
        {
            "You have " + digest.Unread + " unread " + (digest.Unread == 1 ? "email." : "emails."),
        };

        // One line per distinct subject, newest first, so a thread is not listed several times.
        var actions = digest.Messages
            .Where(m => m.Category == MailCategory.NeedsAction)
            .GroupBy(m => MailDigestBuilder.CleanSubject(m.Mail.Subject), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        if (actions.Count == 0)
        {
            lines.Add("Nothing needs a reply.");
        }
        else
        {
            lines.Add(actions.Count == 1 ? "One needs your action:" : actions.Count + " need your action:");
            foreach (var m in actions.Take(Math.Max(1, maxActions)))
            {
                var when = Deadline(m.Mail.Subject, m.Mail.Snippet);
                lines.Add("- " + m.Name + ": " + MailDigestBuilder.CleanSubject(m.Mail.Subject) + (when == null ? "" : " (" + when + ")"));
            }
            if (actions.Count > maxActions)
                lines.Add("And " + (actions.Count - maxActions) + " more in the Mail tab.");
        }

        int security = Count(digest, MailCategory.Security);
        if (security > 0)
            lines.Add(security + (security == 1 ? " security notice" : " security notices") + ". Check them if you did not just sign in.");

        var rest = new List<string>();
        AddCount(rest, digest, MailCategory.Receipt, "receipt", "receipts");
        AddCount(rest, digest, MailCategory.Update, "update", "updates");
        AddCount(rest, digest, MailCategory.Promotion, "promotion", "promotions");
        if (rest.Count > 0) lines.Add("Also " + string.Join(", ", rest) + ". Safe to leave for later.");

        return string.Join("\n", lines);
    }

    /// <summary>"by friday" from the subject or preview, or null when no deadline is written in it.</summary>
    public static string Deadline(string subject, string snippet)
    {
        var match = DeadlinePhrase.Match((subject ?? "") + " " + (snippet ?? ""));
        return match.Success ? match.Value.ToLowerInvariant() : null;
    }

    private static int Count(MailDigest digest, MailCategory category) =>
        digest.Counts.TryGetValue(category, out var n) ? n : 0;

    private static void AddCount(List<string> parts, MailDigest digest, MailCategory category, string singular, string plural)
    {
        int n = Count(digest, category);
        if (n > 0) parts.Add(n + " " + (n == 1 ? singular : plural));
    }
}
