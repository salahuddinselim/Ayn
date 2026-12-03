using System;
using System.Collections.Generic;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

/// <summary>The inbox briefing: what needs you, by when, what to check, and what can wait.</summary>
public class MailBriefingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 17, 45, 0, TimeSpan.Zero);

    private static MailPreview Mail(string from, string subject, string snippet, int minutesAgo) =>
        new(Guid.NewGuid().ToString("N"), from, subject, Now.AddMinutes(-minutesAgo), true, snippet);

    [Fact]
    public void Briefing_SplitsTenEmailsIntoWhatMattersAndWhatCanWait()
    {
        var mail = new List<MailPreview>
        {
            Mail("Sara Khan <sara@example.com>", "Project report due", "Hi, please send the final report by Friday.", 1),
            Mail("HR <hr@acme.example>", "Interview confirmation", "Please confirm your interview slot tomorrow.", 2),
            Mail("Google <no-reply@accounts.google.com>", "Your verification code", "Your code is 482913.", 3),
            Mail("Shop <orders@shop.example>", "Your invoice #22", "Payment received. Receipt attached.", 4),
            Mail("Shop <deals@shop.example>", "Weekend sale: 50% off", "Limited time offer, shop now.", 5),
            Mail("Shop <deals@shop.example>", "Mega sale ends tonight", "Save 30% today only.", 6),
            Mail("Shop <deals@shop.example>", "Newsletter", "Our latest deals and discount coupons.", 7),
            Mail("GitHub <noreply@github.com>", "Your weekly digest", "Activity in your repositories.", 8),
            Mail("Bank <alerts@bank.example>", "Statement ready", "Your monthly statement is available.", 9),
            Mail("Friend <friend@example.com>", "Lunch?", "Are you free this week?", 10),
        };

        var text = MailBriefing.Build(new MailSnapshot(10, mail, Now));

        Assert.Contains("You have 10 unread emails.", text);
        Assert.Contains("2 need your action:", text);
        Assert.Contains("Sara Khan: Project report due (by friday)", text);
        Assert.Contains("HR: Interview confirmation", text);
        Assert.Contains("1 security notice", text);
        Assert.Contains("receipt", text);
        Assert.Contains("promotions", text);
        Assert.DoesNotContain("482913", text);
    }

    [Fact]
    public void Briefing_OneThreadIsListedOnce()
    {
        var mail = new List<MailPreview>
        {
            Mail("Sara <sara@example.com>", "Report due", "Send it by Friday.", 1),
            Mail("Sara <sara@example.com>", "Report due", "Reminder: send it by Friday.", 2),
        };

        var text = MailBriefing.Build(new MailSnapshot(2, mail, Now));

        Assert.Contains("One needs your action:", text);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "Report due"));
    }

    [Fact]
    public void Briefing_NothingToDo_SaysSo()
    {
        var mail = new List<MailPreview> { Mail("Friend <f@example.com>", "Lunch?", "Are you free?", 1) };

        var text = MailBriefing.Build(new MailSnapshot(1, mail, Now));

        Assert.Contains("Nothing needs a reply.", text);
    }

    [Fact]
    public void Briefing_EmptyInbox_SaysNoUnreadMail()
    {
        Assert.Equal("No unread mail.", MailBriefing.Build(new MailSnapshot(0, Array.Empty<MailPreview>(), Now)));
    }

    [Fact]
    public void Briefing_MissingSnapshot_SaysNotSynced() =>
        Assert.Equal("Mail is not synced yet.", MailBriefing.Build(null));

    [Theory]
    [InlineData("Report due", "Please send it by Friday.", "by friday")]
    [InlineData("Form", "The deadline is 5 Dec.", "deadline is 5 dec")]
    [InlineData("Hi", "Nothing about dates here.", null)]
    public void Deadline_FindsTheDatePhrase(string subject, string snippet, string expected) =>
        Assert.Equal(expected, MailBriefing.Deadline(subject, snippet));
}
