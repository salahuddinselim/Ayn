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

    /// <summary>
    /// A structured digest of the most recent <paramref name="count"/> emails: an overview of their categories, the
    /// mail that needs a reply (with any deadline), the security notices, and one numbered line per email with the
    /// sender, subject and key point. Pure text, so it reads the same in the chat and when spoken.
    /// </summary>
    public static string BuildRecent(MailSnapshot snapshot, int count = 10, int maxActions = 5, int maxSecurity = 3)
    {
        if (snapshot == null) return "Mail is not synced yet.";

        int take = Math.Clamp(count, 1, 25);
        var recent = (snapshot.Latest ?? Array.Empty<MailPreview>())
            .OrderByDescending(m => m.Date)
            .Take(take)
            .Select(MailDigestBuilder.Describe)
            .ToList();
        if (recent.Count == 0) return "No mail found in your inbox.";

        var lines = new List<string>
        {
            "Your last " + recent.Count + " " + (recent.Count == 1 ? "email" : "emails") + " (" + snapshot.Unread + " unread overall).",
        };

        // Overview: how the recent mail splits up.
        var overview = new List<string>();
        AddOverview(overview, recent, MailCategory.NeedsAction, "needs a reply", "need a reply");
        AddOverview(overview, recent, MailCategory.Security, "security notice", "security notices");
        AddOverview(overview, recent, MailCategory.Receipt, "receipt", "receipts");
        AddOverview(overview, recent, MailCategory.Update, "update", "updates");
        AddOverview(overview, recent, MailCategory.Promotion, "promotion", "promotions");
        lines.Add("Overview: " + (overview.Count == 0 ? "nothing to sort." : string.Join(", ", overview) + "."));

        // Urgent or actionable items, one per subject, with the deadline when the mail states one.
        var actions = recent
            .Where(m => m.Category == MailCategory.NeedsAction)
            .GroupBy(m => MailDigestBuilder.CleanSubject(m.Mail.Subject), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
        lines.Add("");
        if (actions.Count == 0)
        {
            lines.Add("Needs your action: nothing in these emails.");
        }
        else
        {
            lines.Add("Needs your action:");
            foreach (var m in actions.Take(Math.Max(1, maxActions)))
            {
                var when = Deadline(m.Mail.Subject, m.Mail.Snippet);
                lines.Add("- " + m.Name + ": " + MailDigestBuilder.CleanSubject(m.Mail.Subject) + (when == null ? "" : " (" + when + ")"));
            }
            if (actions.Count > maxActions) lines.Add("And " + (actions.Count - maxActions) + " more.");
        }

        var security = recent.Where(m => m.Category == MailCategory.Security).Take(Math.Max(1, maxSecurity)).ToList();
        if (security.Count > 0)
        {
            lines.Add("");
            lines.Add("Security notices (check them if you did not just sign in):");
            foreach (var m in security)
            {
                lines.Add("- " + m.Name + ": " + MailDigestBuilder.CleanSubject(m.Mail.Subject));
            }
        }

        lines.Add("");
        lines.Add("Latest " + recent.Count + ":");
        for (int i = 0; i < recent.Count; i++)
        {
            var m = recent[i];
            var subject = MailDigestBuilder.CleanSubject(m.Mail.Subject);
            var line = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + ". " + m.Name + " · " + subject;
            if (!string.IsNullOrWhiteSpace(m.Gist) && !string.Equals(m.Gist, subject, StringComparison.OrdinalIgnoreCase))
            {
                line += ". " + m.Gist;
            }
            lines.Add(line);
        }

        return string.Join("\n", lines);
    }

    private static void AddOverview(List<string> parts, IReadOnlyList<DigestMessage> recent, MailCategory category, string singular, string plural)
    {
        int n = recent.Count(m => m.Category == category);
        if (n > 0) parts.Add(n + " " + (n == 1 ? singular : plural));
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
