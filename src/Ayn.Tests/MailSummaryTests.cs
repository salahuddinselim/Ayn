using System;
using System.Collections.Generic;
using System.Linq;
using WindowsBuddy.Extras;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>The "last N emails" digest: structure, deadlines, security notices, and the count the request asks for.</summary>
public class MailSummaryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    private static MailPreview Mail(int ageHours, string from, string subject, string snippet = "", bool unread = true) =>
        new(Guid.NewGuid().ToString("N"), from, subject, Now.AddHours(-ageHours), unread, snippet);

    private static MailSnapshot Snapshot(params MailPreview[] latest) =>
        new(Unread: latest.Count(m => m.IsUnread), Latest: latest, FetchedAt: Now);

    [Fact]
    public void Digest_HasAnOverviewAndANumberedLinePerEmail()
    {
        var snapshot = Snapshot(
            Mail(1, "Alice Smith <alice@example.com>", "Project status", "Can you reply by Friday?"),
            Mail(2, "Bank <alerts@bank.example>", "Your one-time code is 448812"),
            Mail(3, "Shop <deals@shop.example>", "50% off this weekend, unsubscribe any time"),
            Mail(4, "Team <team@example.com>", "Weekly update"));

        var text = MailBriefing.BuildRecent(snapshot, count: 4);
        var lines = text.Split('\n');

        Assert.Equal("Your last 4 emails (4 unread overall).", lines[0]);
        Assert.StartsWith("Overview: ", lines[1]);
        Assert.Contains("needs a reply", lines[1]);
        Assert.Contains("security notice", lines[1]);
        Assert.Contains("promotion", lines[1]);
        Assert.Contains("1. Alice Smith · Project status", text);
        Assert.Contains("Latest 4:", text);
        Assert.Contains("4. Team · Weekly update", text);
    }

    [Fact]
    public void Digest_ListsTheActionItemWithItsDeadline()
    {
        var snapshot = Snapshot(Mail(1, "Alice Smith <alice@example.com>", "Please reply: budget", "The report is due by friday."));

        var text = MailBriefing.BuildRecent(snapshot, count: 1);

        Assert.Contains("Needs your action:", text);
        Assert.Contains("- Alice Smith: Please reply: budget (by friday)", text);
    }

    [Fact]
    public void Digest_ShowsSecurityNoticesSeparately()
    {
        var snapshot = Snapshot(Mail(1, "Google <no-reply@accounts.example>", "Security alert: new sign-in"));

        var text = MailBriefing.BuildRecent(snapshot, count: 1);

        Assert.Contains("Security notices (check them if you did not just sign in):", text);
        Assert.Contains("Google", text);
    }

    [Fact]
    public void Digest_SaysWhenNothingNeedsAnAction()
    {
        var snapshot = Snapshot(Mail(1, "Team <team@example.com>", "Weekly update"));

        var text = MailBriefing.BuildRecent(snapshot, count: 1);

        Assert.Contains("Needs your action: nothing in these emails.", text);
    }

    [Fact]
    public void Digest_OnlyCountsTheMostRecentN()
    {
        var mails = Enumerable.Range(1, 12).Select(i => Mail(i, "Sender " + i + " <s" + i + "@example.com>", "Subject " + i)).ToArray();

        var text = MailBriefing.BuildRecent(Snapshot(mails), count: 10);

        Assert.StartsWith("Your last 10 emails", text);
        Assert.Contains("Latest 10:", text);
        Assert.Contains("Subject 1", text);
        Assert.DoesNotContain("Subject 11", text);
    }

    [Fact]
    public void Digest_WithNoMail_SaysSo()
    {
        Assert.Equal("No mail found in your inbox.", MailBriefing.BuildRecent(Snapshot(), count: 10));
    }

    [Fact]
    public void Digest_WithoutASnapshot_SaysNotSynced()
    {
        Assert.Equal("Mail is not synced yet.", MailBriefing.BuildRecent(null));
    }

    [Theory]
    [InlineData("summarize my last 10 emails", 10)]
    [InlineData("summarise the latest 5 mails", 5)]
    [InlineData("give me a summary of 7 recent emails", 7)]
    [InlineData("summarize my mail", 10)]
    [InlineData("last 99 emails", 25)]
    public void RecentMailCount_ReadsTheRequestedNumber(string text, int expected)
    {
        Assert.Equal(expected, AssistantTools.RecentMailCount(text));
    }
}
