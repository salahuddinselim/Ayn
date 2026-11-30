using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WindowsBuddy.Extras;

public sealed record GoogleEvent(string Title, DateTime Start, DateTime? End, bool AllDay);

public sealed record GmailPreview(string From, string Subject);

public sealed record GmailSummary(int Unread, IReadOnlyList<GmailPreview> Latest);

/// <summary>
/// Reads Google Calendar and Gmail with the user's token, directly from this PC.
/// Read-only scopes: nothing is created, changed or deleted.
/// </summary>
public static class GoogleData
{
    public static async Task<List<GoogleEvent>> EventsAsync(DateTime fromLocal, DateTime toLocal, CancellationToken ct = default)
    {
        var min = fromLocal.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        var max = toLocal.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        var url = "https://www.googleapis.com/calendar/v3/calendars/primary/events?singleEvents=true&orderBy=startTime&maxResults=250"
                  + "&timeMin=" + Uri.EscapeDataString(min) + "&timeMax=" + Uri.EscapeDataString(max);
        using var doc = await GoogleAuth.GetJsonAsync(url, ct);
        var list = new List<GoogleEvent>();
        if (!doc.RootElement.TryGetProperty("items", out var items)) return list;
        foreach (var item in items.EnumerateArray())
        {
            var title = item.TryGetProperty("summary", out var s) ? s.GetString() : null;
            if (!item.TryGetProperty("start", out var start)) continue;
            if (start.TryGetProperty("dateTime", out var dt) && DateTimeOffset.TryParse(dt.GetString(), out var at))
            {
                DateTime? end = null;
                if (item.TryGetProperty("end", out var endEl) && endEl.TryGetProperty("dateTime", out var edt) && DateTimeOffset.TryParse(edt.GetString(), out var eat))
                    end = eat.LocalDateTime;
                list.Add(new GoogleEvent(string.IsNullOrWhiteSpace(title) ? "(no title)" : title, at.LocalDateTime, end, false));
            }
            else if (start.TryGetProperty("date", out var d) && DateTime.TryParseExact(d.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                list.Add(new GoogleEvent(string.IsNullOrWhiteSpace(title) ? "(no title)" : title, day, day.AddDays(1), true));
            }
        }
        return list.OrderBy(e => e.Start).ToList();
    }

    public static async Task<GmailSummary> GmailAsync(int latestCount = 5, CancellationToken ct = default)
    {
        using var label = await GoogleAuth.GetJsonAsync("https://gmail.googleapis.com/gmail/v1/users/me/labels/INBOX", ct);
        int unread = label.RootElement.TryGetProperty("messagesUnread", out var u) ? u.GetInt32() : 0;

        using var list = await GoogleAuth.GetJsonAsync($"https://gmail.googleapis.com/gmail/v1/users/me/messages?labelIds=INBOX&maxResults={latestCount}", ct);
        var previews = new List<GmailPreview>();
        if (list.RootElement.TryGetProperty("messages", out var msgs))
        {
            foreach (var m in msgs.EnumerateArray())
            {
                var id = m.GetProperty("id").GetString();
                using var msg = await GoogleAuth.GetJsonAsync(
                    $"https://gmail.googleapis.com/gmail/v1/users/me/messages/{id}?format=metadata&metadataHeaders=From&metadataHeaders=Subject", ct);
                string from = "(unknown sender)", subject = "(no subject)";
                if (msg.RootElement.TryGetProperty("payload", out var payload) && payload.TryGetProperty("headers", out var headers))
                {
                    foreach (var h in headers.EnumerateArray())
                    {
                        var name = h.GetProperty("name").GetString();
                        var value = h.GetProperty("value").GetString();
                        if (string.Equals(name, "From", StringComparison.OrdinalIgnoreCase)) from = value;
                        else if (string.Equals(name, "Subject", StringComparison.OrdinalIgnoreCase)) subject = value;
                    }
                }
                previews.Add(new GmailPreview(from, subject));
            }
        }
        return new GmailSummary(unread, previews);
    }
}
