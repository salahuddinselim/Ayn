using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace WindowsBuddy.Extras;

/// <summary>What kind of action a message asks for. Drives the coloured tag on each agenda row.</summary>
public enum AgendaKind
{
    Deadline,
    Meeting,
    Reply,
    Reminder,
}

/// <summary>What a message is, for grouping. Shown as a small tag on each card.</summary>
public enum MailCategory
{
    NeedsAction,
    Security,
    Receipt,
    Update,
    Promotion,
    Other,
}

/// <summary>One thing to do or attend, taken from a message.</summary>
public sealed record AgendaItem(AgendaKind Kind, string Title, string From, DateTimeOffset Date);

/// <summary>A message with its category, a one-line gist and a short sender name.</summary>
public sealed record DigestMessage(MailPreview Mail, MailCategory Category, string Gist, string Name);

/// <summary>
/// The data behind the Mail panel and the Settings summary: unread count, sync state, agenda items, the category
/// counts and the latest messages. Built from a <see cref="MailSnapshot"/> with no UI in it, so it is unit-tested directly.
/// </summary>
public sealed record MailDigest(
    int Unread,
    DateTimeOffset SyncedAt,
    bool FromCache,
    IReadOnlyList<AgendaItem> Agenda,
    IReadOnlyList<DigestMessage> Messages,
    IReadOnlyDictionary<MailCategory, int> Counts);

public static class MailDigestBuilder
{
    /// <summary>Checked in order, so the most specific kind wins. Whole words only.</summary>
    private static readonly (AgendaKind Kind, Regex Pattern)[] Rules =
    {
        (AgendaKind.Deadline, WordsPattern("deadline", "due", "submit", "submission", "assignment", "exam")),
        (AgendaKind.Meeting, WordsPattern("meeting", "interview", "appointment", "agenda", "rsvp", "invitation")),
        (AgendaKind.Reply, WordsPattern("reply", "respond", "approve", "confirm", "action")),
        (AgendaKind.Reminder, WordsPattern("reminder", "tomorrow", "today")),
    };

    /// <summary>
    /// Mail that is a notice or a one-time code, not something to do: "your pin is 449827", sign-in and security alerts.
    /// Their wording would otherwise match the action words and show up as agenda items.
    /// </summary>
    private static readonly Regex NotAnAction = new(
        @"\b\d{5,8}\b|\b(verification|one[- ]time|otp|security alert|sign[- ]in|new sign|new device|password was changed|account recovered)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex SecurityWords = new(
        @"\b\d{5,8}\b|security|sign[- ]in|verification|verify|one[- ]time|otp|pin is|password|new device|recovered|suspicious",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ReminderSubject = new(@"\b(reminder|remind|due)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ReceiptWords = new(
        @"\b(receipt|invoice|payment|paid|order|bill|billing|statement|subscription|renewal|renews|charged|refund)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex PromotionWords = new(
        @"\b(sale|offer|discount|coupon|deal|deals|newsletter|unsubscribe|limited time|shop|save \d+%|\d+% off)\b|% off",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex UpdateWords = new(
        @"\b(welcome|activity|update|updates|notification|invited|mentioned|commented|digest|weekly|shared with you|report|version)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ImageTag = new(@"\[image:[^\]]*\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex AngleUrl = new(@"<https?://[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex QuotedPrintableToken = new(@"(?<=\s|^)=[0-9A-Fa-f]{0,2}(?=\s|$)", RegexOptions.CultureInvariant);
    private static readonly Regex Greeting = new(@"^(hi|hello|hey|dear)\b[^,\n]{0,40},\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex FirstSentence = new(@"^(.+?[.!?])(\s|$)", RegexOptions.CultureInvariant);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant);

    /// <summary>
    /// Builds the digest. Agenda items come from the newest messages first, one per subject, up to
    /// <paramref name="maxAgenda"/>. Messages are newest first and capped at <paramref name="maxMessages"/>. The
    /// category counts cover every message in the snapshot, not only the shown ones.
    /// </summary>
    public static MailDigest Build(MailSnapshot snapshot, int maxAgenda = 5, int maxMessages = 10)
    {
        if (snapshot == null)
            return new MailDigest(0, DateTimeOffset.MinValue, true, Array.Empty<AgendaItem>(),
                Array.Empty<DigestMessage>(), new Dictionary<MailCategory, int>());

        var ordered = (snapshot.Latest ?? Array.Empty<MailPreview>()).OrderByDescending(m => m.Date).ToList();
        var described = ordered.Select(Describe).ToList();

        var agenda = new List<AgendaItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in described)
        {
            if (agenda.Count >= maxAgenda) break;
            if (d.Category != MailCategory.NeedsAction) continue;
            var title = CleanSubject(d.Mail.Subject);
            if (!seen.Add(title)) continue;
            var kind = Classify(title + " " + CleanSnippet(d.Mail.Snippet)) ?? AgendaKind.Reply;
            agenda.Add(new AgendaItem(kind, title, d.Name, d.Mail.Date));
        }

        var counts = described.GroupBy(d => d.Category).ToDictionary(g => g.Key, g => g.Count());
        return new MailDigest(snapshot.Unread, snapshot.FetchedAt, snapshot.FromCache,
            agenda, described.Take(Math.Max(0, maxMessages)).ToList(), counts);
    }

    /// <summary>The category, sender name and gist of one message.</summary>
    public static DigestMessage Describe(MailPreview mail)
    {
        var subject = CleanSubject(mail.Subject);
        var snippet = CleanSnippet(mail.Snippet);
        return new DigestMessage(mail, Categorize(subject, snippet), Gist(subject, snippet), DisplayName(mail.From));
    }

    /// <summary>
    /// The category of a message. Notices and one-time codes are checked before the action words, so a
    /// "confirm your email" code is a security notice rather than something to do.
    /// </summary>
    public static MailCategory Categorize(string subject, string snippet)
    {
        var text = subject + " " + snippet;
        var kind = NotAnAction.IsMatch(subject) ? null : Classify(text);
        var promotion = PromotionWords.IsMatch(text);
        // Deadline, meeting and reply words are clear asks. "today" or "tomorrow" alone is not: it appears in
        // promotions all the time, so a reminder only counts when the subject itself says so, and never in a promotion.
        bool strong = kind is AgendaKind.Deadline or AgendaKind.Meeting or AgendaKind.Reply;
        bool reminder = kind is AgendaKind.Reminder && !promotion && ReminderSubject.IsMatch(subject);
        if (strong || reminder) return MailCategory.NeedsAction;
        if (SecurityWords.IsMatch(text)) return MailCategory.Security;
        if (ReceiptWords.IsMatch(text)) return MailCategory.Receipt;
        if (promotion) return MailCategory.Promotion;
        if (UpdateWords.IsMatch(text)) return MailCategory.Update;
        return MailCategory.Other;
    }

    /// <summary>
    /// One line that says what the message is about: the first sentence of the preview, without the greeting,
    /// cut at a word. Falls back to the subject when the preview is empty.
    /// </summary>
    public static string Gist(string subject, string snippet)
    {
        var text = Greeting.Replace(snippet ?? "", "").Trim();
        var match = FirstSentence.Match(text);
        var sentence = match.Success ? match.Groups[1].Value : text;
        if (sentence.Length == 0) return subject;
        return Truncate(sentence, 120);
    }

    /// <summary>The kind of action a text asks for, or null when it asks for none.</summary>
    public static AgendaKind? Classify(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        foreach (var (kind, pattern) in Rules)
            if (pattern.IsMatch(text)) return kind;
        return null;
    }

    /// <summary>
    /// The name to show for a sender. "\"LinkedIn\" &lt;no-reply@linkedin.com&gt;" becomes "LinkedIn". An address with
    /// no name becomes the part before the @.
    /// </summary>
    public static string DisplayName(string from)
    {
        if (string.IsNullOrWhiteSpace(from)) return "Unknown sender";
        var text = from.Trim();
        int lt = text.IndexOf('<');
        if (lt > 0)
        {
            var name = text.Substring(0, lt).Trim().Trim('"').Trim();
            if (name.Length > 0) return name;
        }
        // No display name: a plain name stays as it is, an address shows the part before the @.
        if (lt < 0 && !text.Contains('@')) return text.Trim('"').Trim() is { Length: > 0 } plain ? plain : "Unknown sender";
        var address = lt >= 0 ? text.Substring(lt + 1).TrimEnd('>').Trim() : text;
        int at = address.IndexOf('@');
        var local = at > 0 ? address.Substring(0, at) : address;
        return local.Length > 0 ? local : "Unknown sender";
    }

    /// <summary>Up to two initials for the avatar: "Salah Uddin" gives "SU", "LinkedIn" gives "L".</summary>
    public static string Initials(string displayName)
    {
        var words = (displayName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "?";
        return string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
    }

    /// <summary>A subject with spaces tidied, or "(no subject)" when it is empty.</summary>
    public static string CleanSubject(string subject)
    {
        var text = Spaces.Replace(subject ?? "", " ").Trim();
        return text.Length == 0 ? "(no subject)" : text;
    }

    /// <summary>
    /// A preview with the leftovers of HTML mail removed: "[image: …]" tags, angle-bracket links and the
    /// stray "=" or "=8" tokens from quoted-printable encoding.
    /// </summary>
    public static string CleanSnippet(string snippet)
    {
        if (string.IsNullOrWhiteSpace(snippet)) return "";
        var text = ImageTag.Replace(snippet, " ");
        text = AngleUrl.Replace(text, " ");
        text = QuotedPrintableToken.Replace(text, " ");
        return Spaces.Replace(text, " ").Trim();
    }

    /// <summary>"3:42 PM" today, "Yesterday", the weekday within a week, otherwise "3 Dec".</summary>
    public static string RelativeDate(DateTimeOffset date, DateTimeOffset now)
    {
        if (date == DateTimeOffset.MinValue) return "";
        var local = date.ToLocalTime();
        var today = now.ToLocalTime().Date;
        if (local.Date == today) return local.ToString("h:mm tt", CultureInfo.InvariantCulture);
        if (local.Date == today.AddDays(-1)) return "Yesterday";
        if (local.Date > today.AddDays(-7)) return local.ToString("ddd", CultureInfo.InvariantCulture);
        return local.ToString("d MMM", CultureInfo.InvariantCulture);
    }

    /// <summary>"3 need action · 2 security · 4 updates", largest groups first, empty groups left out.</summary>
    public static string CountLine(IReadOnlyDictionary<MailCategory, int> counts)
    {
        var parts = counts
            .Where(kv => kv.Value > 0)
            .OrderBy(kv => kv.Key == MailCategory.Other ? 1 : 0)   // "other" always last
            .ThenByDescending(kv => kv.Value)
            .Select(kv => kv.Value + " " + Label(kv.Key, kv.Value));
        return string.Join(" · ", parts);
    }

    public static string Label(MailCategory category, int count = 1) => category switch
    {
        MailCategory.NeedsAction => count == 1 ? "action" : "actions",
        MailCategory.Security => "security",
        MailCategory.Receipt => count == 1 ? "receipt" : "receipts",
        MailCategory.Update => count == 1 ? "update" : "updates",
        MailCategory.Promotion => count == 1 ? "promo" : "promos",
        _ => "other",
    };

    private static string Truncate(string text, int max)
    {
        if (text.Length <= max) return text;
        var cut = text.LastIndexOf(' ', max - 1);
        return (cut > max / 2 ? text.Substring(0, cut) : text.Substring(0, max - 1)) + "…";
    }

    private static Regex WordsPattern(params string[] words) =>
        new(@"\b(" + string.Join("|", words.Select(Regex.Escape)) + @")\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
