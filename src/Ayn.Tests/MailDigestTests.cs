using System;
using System.Linq;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

/// <summary>The data behind the mail cards: sender names, cleaned previews, and the agenda that the panel shows.</summary>
public class MailDigestTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 17, 45, 0, TimeSpan.Zero);

    private static MailPreview Mail(string subject, string from = "\"Dropbox\" <no-reply@dropbox.com>", string snippet = "", bool unread = true, int daysAgo = 0) =>
        new(Guid.NewGuid().ToString("N"), from, subject, Now.AddDays(-daysAgo), unread, snippet);

    [Theory]
    [InlineData("\"LinkedIn\" <security-noreply@linkedin.com>", "LinkedIn")]
    [InlineData("Dropbox <no-reply@dropbox.com>", "Dropbox")]
    [InlineData("<billing@shop.example>", "billing")]
    [InlineData("no-reply@example.com", "no-reply")]
    [InlineData("Plain Name", "Plain Name")]
    [InlineData("", "Unknown sender")]
    public void DisplayName_ShowsTheNameNotTheAddress(string from, string expected) =>
        Assert.Equal(expected, MailDigestBuilder.DisplayName(from));

    [Theory]
    [InlineData("SU", "Salah Uddin")]
    [InlineData("L", "LinkedIn")]
    [InlineData("?", "")]
    public void Initials_AreTakenFromTheFirstTwoWords(string expected, string name) =>
        Assert.Equal(expected, MailDigestBuilder.Initials(name));

    [Fact]
    public void CleanSnippet_RemovesImageTagsLinksAndQuotedPrintableLeftovers()
    {
        var raw = "[image: Google] LinkedIn was granted access. Check activity <https://accounts.google.com/Accou...> Dropbox Passwords is the solution   =   =8";

        var clean = MailDigestBuilder.CleanSnippet(raw);

        Assert.DoesNotContain("[image", clean);
        Assert.DoesNotContain("https://", clean);
        Assert.DoesNotContain(" =8", clean);
        Assert.EndsWith("solution", clean);
        Assert.DoesNotContain("  ", clean);
    }

    [Fact]
    public void CleanSnippet_KeepsOrdinaryWordsThatContainAnEqualsSign()
    {
        Assert.Equal("a=b and x=1", MailDigestBuilder.CleanSnippet("a=b and x=1"));
    }

    [Theory]
    [InlineData("Please submit your assignment by Friday", AgendaKind.Deadline)]
    [InlineData("Interview invitation for Tuesday", AgendaKind.Meeting)]
    [InlineData("Action needed: approve the expense", AgendaKind.Reply)]
    [InlineData("Reminder: renewal", AgendaKind.Reminder)]
    [InlineData("Your monthly statement is ready", null)]
    [InlineData("Issued a new card", null)] // "issued" must not match "due"
    public void Classify_FindsTheKindOfAction(string text, AgendaKind? expected) =>
        Assert.Equal(expected, MailDigestBuilder.Classify(text));

    [Fact]
    public void Build_AgendaHasOneItemPerSubject_NewestFirst_AndSkipsMailWithNoAction()
    {
        var snapshot = new MailSnapshot(4, new[]
        {
            Mail("Statement is ready", daysAgo: 0),
            Mail("Exam on Monday", daysAgo: 1),
            Mail("Exam on Monday", daysAgo: 2),
            Mail("Please reply by noon", daysAgo: 3),
        }, Now);

        var digest = MailDigestBuilder.Build(snapshot);

        Assert.Equal(2, digest.Agenda.Count);
        Assert.Equal("Exam on Monday", digest.Agenda[0].Title);
        Assert.Equal(AgendaKind.Deadline, digest.Agenda[0].Kind);
        Assert.Equal("Please reply by noon", digest.Agenda[1].Title);
    }

    [Fact]
    public void Build_OneTimeCodesAndSecurityNotices_AreNotAgendaItems()
    {
        var snapshot = new MailSnapshot(3, new[]
        {
            Mail("Salah Uddin, your pin is 449827. Please confirm your email address", from: "\"LinkedIn Messages\" <security-noreply@linkedin.com>"),
            Mail("Security alert", from: "\"Google\" <no-reply@accounts.google.com>", snippet: "A new sign-in on Windows. Confirm this was you"),
            Mail("Please reply by noon", daysAgo: 1),
        }, Now);

        var digest = MailDigestBuilder.Build(snapshot);

        Assert.Equal(new[] { "Please reply by noon" }, digest.Agenda.Select(a => a.Title));
    }

    [Fact]
    public void Build_AgendaIsCappedAtTheLimit()
    {
        var snapshot = new MailSnapshot(10, Enumerable.Range(1, 10).Select(i => Mail("Due task " + i, daysAgo: i)).ToArray(), Now);

        var digest = MailDigestBuilder.Build(snapshot, maxAgenda: 3);

        Assert.Equal(3, digest.Agenda.Count);
    }

    [Fact]
    public void Build_MessagesAreNewestFirst_AndCapped()
    {
        var snapshot = new MailSnapshot(12, Enumerable.Range(1, 12).Select(i => Mail("Hello " + i, daysAgo: i)).ToArray(), Now);

        var digest = MailDigestBuilder.Build(snapshot, maxMessages: 5);

        Assert.Equal(5, digest.Messages.Count);
        Assert.Equal("Hello 1", digest.Messages[0].Mail.Subject);
        Assert.True(digest.Messages[0].Mail.Date > digest.Messages[4].Mail.Date);
    }

    [Fact]
    public void Build_KeepsTheUnreadTotal_NotJustTheShownRows()
    {
        var snapshot = new MailSnapshot(3044, new[] { Mail("Hello") }, Now);

        var digest = MailDigestBuilder.Build(snapshot);

        Assert.Equal(3044, digest.Unread);
    }

    [Theory]
    [InlineData("Please submit your assignment by Friday", "", MailCategory.NeedsAction)]
    [InlineData("Security alert", "A new sign-in on Windows", MailCategory.Security)]
    [InlineData("Salah Uddin, your pin is 449827", "Please confirm your email address", MailCategory.Security)]
    [InlineData("Your receipt from Shop", "Order #1234 has been paid", MailCategory.Receipt)]
    [InlineData("Welcome to Dropbox", "Let's get started", MailCategory.Update)]
    [InlineData("Access your files anywhere", "Dropbox goes everywhere", MailCategory.Other)]
    [InlineData("Summer sale", "Save 40% off everything, limited time", MailCategory.Promotion)]
    [InlineData("LAST DAY: 50% OFF UNLIMITED", "Sale ends today", MailCategory.Promotion)]
    [InlineData("Reminder: your renewal", "Your plan renews soon", MailCategory.NeedsAction)]
    [InlineData("Freebuff Holiday Day 2", "Happy holidays from the team, see you today", MailCategory.Other)]
    public void Categorize_GroupsEachMessageByWhatItIs(string subject, string snippet, MailCategory expected) =>
        Assert.Equal(expected, MailDigestBuilder.Categorize(subject, snippet));

    [Fact]
    public void Gist_IsTheFirstSentenceWithoutTheGreeting()
    {
        var gist = MailDigestBuilder.Gist("New device registration",
            "Hi Salah Uddin, You've successfully activated Remember me on a new device. For further queries contact support.");

        Assert.Equal("You've successfully activated Remember me on a new device.", gist);
    }

    [Fact]
    public void Gist_FallsBackToTheSubject_WhenThereIsNoPreview() =>
        Assert.Equal("Let's get started", MailDigestBuilder.Gist("Let's get started", ""));

    [Fact]
    public void Gist_IsCutAtAWord_WhenTheSentenceIsLong()
    {
        var gist = MailDigestBuilder.Gist("s", new string('a', 10) + " " + new string('b', 200));

        Assert.True(gist.Length <= 121);
        Assert.EndsWith("…", gist);
    }

    [Fact]
    public void Build_CountsEveryMessage_AndTheCountLineNamesTheGroups()
    {
        var snapshot = new MailSnapshot(5, new[]
        {
            Mail("Security alert", from: "\"Google\" <no-reply@accounts.google.com>", snippet: "A new sign-in on Windows"),
            Mail("Security alert", from: "\"Google\" <no-reply@accounts.google.com>", snippet: "A new sign-in on Windows", daysAgo: 1),
            Mail("Welcome to Dropbox", snippet: "Let's get started", daysAgo: 2),
            Mail("Please submit your assignment", daysAgo: 3),
        }, Now);

        var digest = MailDigestBuilder.Build(snapshot, maxMessages: 2);

        Assert.Equal(2, digest.Messages.Count);
        Assert.Equal(2, digest.Counts[MailCategory.Security]);
        Assert.Equal(1, digest.Counts[MailCategory.Update]);
        var line = MailDigestBuilder.CountLine(digest.Counts);
        Assert.StartsWith("2 security", line);
        Assert.Contains("1 action", line);
        Assert.Contains("1 update", line);
    }

    [Fact]
    public void Build_NullSnapshot_GivesAnEmptyDigest()
    {
        var digest = MailDigestBuilder.Build(null);

        Assert.Equal(0, digest.Unread);
        Assert.Empty(digest.Agenda);
        Assert.Empty(digest.Messages);
    }

    [Fact]
    public void RelativeDate_IsTodayYesterdayOrDate()
    {
        var local = Now.ToLocalTime();
        Assert.Equal(local.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture),
            MailDigestBuilder.RelativeDate(Now, Now));
        Assert.Equal("Yesterday", MailDigestBuilder.RelativeDate(Now.AddDays(-1), Now));
        Assert.Equal(local.AddDays(-30).ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture),
            MailDigestBuilder.RelativeDate(Now.AddDays(-30), Now));
    }
}
