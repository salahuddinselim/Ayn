using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ayn.Agent;
using WindowsBuddy.Extras;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Covers the zero-OAuth Gmail / Google Calendar integration: DPAPI storage, RFC 5545
/// recurrence, offline cache preservation, and grounded LLM tool routing. No network is used.
/// </summary>
public sealed class ZeroOAuthIntegrationTests : IDisposable
{
    private readonly string _dir;

    public ZeroOAuthIntegrationTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "AynZeroOAuthTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    [Fact]
    public void Vault_RoundTripsSecretsWithDpapi()
    {
        var path = Path.Combine(_dir, "vault.dat");
        var vault = new CredentialVaultService(path);
        vault.SetGmail("user@gmail.com", "abcd efgh ijkl mnop");
        vault.SetCalendar("https://calendar.google.com/calendar/ical/x/private-SECRET/basic.ics");

        var bytes = File.ReadAllBytes(path);
        var onDisk = Encoding.UTF8.GetString(bytes);
        Assert.DoesNotContain("abcdefghijklmnop", onDisk);
        Assert.DoesNotContain("private-SECRET", onDisk);
        Assert.Contains("vault", vault.VaultPath);

        var reopened = new CredentialVaultService(path);
        Assert.Equal("user@gmail.com", reopened.Data.GmailAddress);
        Assert.Equal("abcdefghijklmnop", reopened.Data.AppPassword);
        Assert.Contains("private-SECRET", reopened.Data.CalendarIcsUrl);
        Assert.True(reopened.Data.HasGmail);
        Assert.True(reopened.Data.HasCalendar);

        reopened.ClearGmail();
        Assert.False(new CredentialVaultService(path).Data.HasGmail);
        Assert.Equal("u***@gmail.com", CredentialVaultService.MaskAddress("user@gmail.com"));
    }

    [Fact]
    public void Vault_RejectsNonSixteenCharacterAppPassword()
    {
        var vault = new CredentialVaultService(Path.Combine(_dir, "vault.dat"));
        Assert.Throws<ArgumentException>(() => vault.SetGmail("user@gmail.com", "short"));
    }

    [Fact]
    public void Ics_ParsesAndExpandsRecurringEvents()
    {
        const string ics = """
            BEGIN:VCALENDAR
            VERSION:2.0
            PRODID:-//Ayn Tests//EN
            BEGIN:VEVENT
            UID:daily-1
            DTSTART:20261201T100000Z
            DTEND:20261201T110000Z
            RRULE:FREQ=DAILY;COUNT=3
            SUMMARY:Daily standup
            LOCATION:Room A
            END:VEVENT
            END:VCALENDAR
            """;
        var from = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Local);
        var events = GoogleIcsCalendarService.Parse(ics, from, from.AddDays(7));
        Assert.Equal(3, events.Count);
        Assert.All(events, e => Assert.Equal("Daily standup", e.Title));
        Assert.Equal("Room A", events[0].Location);
        Assert.Equal(events[0].Start.AddDays(1), events[1].Start);
        Assert.Equal(events[1].Start.AddDays(1), events[2].Start);
    }

    [Fact]
    public void Ics_ExtractsMeetLinkForJoinAction()
    {
        const string ics = """
            BEGIN:VCALENDAR
            VERSION:2.0
            PRODID:-//Ayn Tests//EN
            BEGIN:VEVENT
            UID:meet-1
            DTSTART:20261202T100000Z
            DTEND:20261202T110000Z
            SUMMARY:Design review
            DESCRIPTION:Join at https://meet.google.com/abc-defg-hij now.
            END:VEVENT
            END:VCALENDAR
            """;
        var from = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Local);
        var events = GoogleIcsCalendarService.Parse(ics, from, from.AddDays(7));
        Assert.Single(events);
        Assert.Equal("https://meet.google.com/abc-defg-hij", events[0].Url);
    }

    [Fact]
    public void CalendarCache_WithoutUrl_StillDeserializes()
    {
        const string json = """{"Events":[{"Title":"Standup","Start":"2026-12-01T10:00:00","End":null,"AllDay":false,"Location":"Room A"}],"FetchedAt":"2026-12-01T09:00:00+00:00","FromCache":true,"Error":""}""";
        var snapshot = JsonSerializer.Deserialize<CalendarSnapshot>(json);
        Assert.NotNull(snapshot);
        Assert.Single(snapshot.Events);
        Assert.Equal("", snapshot.Events[0].Url);
    }

    [Fact]
    public void Reminder_FiresOnlyOnceWithinTenMinutes()
    {
        var now = new DateTime(2026, 12, 1, 9, 0, 0);
        var alerted = new HashSet<string>();
        var soon = new CalendarOccurrence("Standup", now.AddMinutes(9), null, false, "");
        var later = new CalendarOccurrence("Lunch", now.AddMinutes(30), null, false, "");

        Assert.True(CalendarReminderRules.ShouldFire(soon, now, alerted));
        Assert.False(CalendarReminderRules.ShouldFire(soon, now, alerted));
        Assert.False(CalendarReminderRules.ShouldFire(later, now, alerted));
        Assert.False(CalendarReminderRules.IsDue(now.AddMinutes(-1), now));
    }

    [Fact]
    public async Task MailCache_SurvivesOfflineFetch()
    {
        var cache = Path.Combine(_dir, "mail-cache.json");
        var seeded = new MailSnapshot(3, new[]
        {
            new MailPreview("1", "boss@example.com", "Report", DateTimeOffset.Now, true, "Please review")
        }, DateTimeOffset.UtcNow.AddMinutes(-5), true);
        File.WriteAllText(cache, JsonSerializer.Serialize(seeded));

        var service = new GmailImapService(new CredentialVaultService(Path.Combine(_dir, "vault.dat")), cache)
        {
            LiveFetcher = _ => throw new IOException("DNS failure")
        };
        var result = await service.SyncAsync(true);
        Assert.True(result.FromCache);
        Assert.Equal(3, result.Unread);
        Assert.Single(result.Latest);
        Assert.Equal("Report", result.Latest[0].Subject);
    }

    [Fact]
    public async Task CalendarCache_SurvivesOfflineFetch()
    {
        var cache = Path.Combine(_dir, "calendar-cache.json");
        var seeded = new CalendarSnapshot(new[]
        {
            new CalendarOccurrence("Standup", DateTime.Now.AddHours(1), null, false, "Room A")
        }, DateTimeOffset.UtcNow.AddMinutes(-5), true);
        File.WriteAllText(cache, JsonSerializer.Serialize(seeded));

        var service = new GoogleIcsCalendarService(
            new CredentialVaultService(Path.Combine(_dir, "vault.dat")), cache)
        {
            LiveFetcher = _ => throw new HttpRequestException("offline")
        };
        var result = await service.SyncAsync(true);
        Assert.True(result.FromCache);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        Assert.Single(result.Events);
        Assert.Equal("Standup", result.Events[0].Title);
    }

    [Fact]
    public async Task LlmToolRouting_ReachesMailAndCalendarTools()
    {
        var tools = new AynToolRegistry();
        var calls = new List<string>();
        tools.Register(new AynTool("get_unread_emails", "mail", JsonDocument.Parse("{}").RootElement.Clone(),
            (_, _) => { calls.Add("mail"); return Task.FromResult("{\"unread\":2}"); }));
        tools.Register(new AynTool("get_today_calendar_events", "calendar", JsonDocument.Parse("{}").RootElement.Clone(),
            (_, _) => { calls.Add("calendar"); return Task.FromResult("Today: Standup"); }));

        Assert.True(ToolCallParser.TryParse("{\"tool\":\"get_unread_emails\",\"arguments\":{}}", out var mailCall));
        Assert.Equal("{\"unread\":2}", await tools.InvokeAsync(mailCall, CancellationToken.None));

        Assert.True(ToolCallParser.TryParse("{\"tool\":\"get_today_calendar_events\",\"arguments\":{}}", out var calendarCall));
        Assert.Equal("Today: Standup", await tools.InvokeAsync(calendarCall, CancellationToken.None));

        Assert.Equal(new[] { "mail", "calendar" }, calls);
        Assert.False(tools.TryGet("powershell_sandbox", out _));
    }

    [Fact]
    public void AssistantRouter_RoutesGroundedVoiceRequests()
    {
        Assert.Equal(AssistantIntent.UnreadMail, AssistantRouter.Route("what mail is unread?"));
        Assert.Equal(AssistantIntent.SummarizeInbox, AssistantRouter.Route("summarize my inbox"));
        Assert.Equal(AssistantIntent.TodayEvents, AssistantRouter.Route("what meetings are on today?"));
        Assert.Equal(AssistantIntent.MorningBriefing, AssistantRouter.Route("give me my morning briefing"));
        Assert.Equal(AssistantIntent.Chat, AssistantRouter.Route("how are you?"));
    }
}
