using System;
using System.Collections.Generic;
using System.IO;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

public class Step1GmailTests
{
    private static string TempVault()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ayn-gmail-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "vault.dat");
    }

    [Theory]
    [InlineData("  Me@Gmail.COM ", "me@gmail.com")]
    [InlineData("user.name@gmail.com", "user.name@gmail.com")]
    [InlineData(null, "")]
    public void Address_IsTrimmedAndLowercased(string raw, string expected)
    {
        Assert.Equal(expected, GmailRules.NormalizeAddress(raw));
    }

    [Theory]
    [InlineData("abcd efgh ijkl mnop", "abcdefghijklmnop")]
    [InlineData("  abcd\tefgh ijkl mnop  ", "abcdefghijklmnop")]
    [InlineData(null, "")]
    public void AppPassword_LosesAllSpaces(string raw, string expected)
    {
        Assert.Equal(expected, GmailRules.NormalizeAppPassword(raw));
    }

    [Theory]
    [InlineData("abcdefghijklmnop", true)]
    [InlineData("abcdefghijklmno", false)]
    [InlineData("abcdefghijklmno1", false)]
    public void AppPassword_MustBeSixteenLetters(string normalized, bool expected)
    {
        Assert.Equal(expected, GmailRules.IsWellFormedAppPassword(normalized));
    }

    [Fact]
    public void ServerSettings_MatchGmailRequirements()
    {
        Assert.Equal("imap.gmail.com", GmailRules.ImapHost);
        Assert.Equal(993, GmailRules.ImapPort);
        Assert.Equal("smtp.gmail.com", GmailRules.SmtpHost);
        Assert.Equal(587, GmailRules.SmtpPort);
    }

    [Fact]
    public void Rejection_GivesAnActionableMessage()
    {
        var message = GmailRules.FriendlyError(new Exception("Application-specific password required: https://support.google.com"));
        Assert.Contains("16-character App Password", message);
        Assert.Contains("myaccount.google.com/apppasswords", message);
    }

    [Fact]
    public void Timeout_SaysToCheckTheConnection()
    {
        var message = GmailRules.FriendlyError(new Exception("The operation timed out."));
        Assert.Contains("Could not reach Gmail", message);
    }

    [Fact]
    public void UnknownError_KeepsItsText()
    {
        Assert.Equal("weird failure", GmailRules.FriendlyError(new Exception("weird failure")));
    }

    [Fact]
    public void SetGmail_StoresNormalizedAddressAndPassword()
    {
        var vault = new CredentialVaultService(TempVault());
        vault.SetGmail("  Me@Gmail.COM ", "abcd efgh ijkl mnop");
        var reloaded = new CredentialVaultService(vault.VaultPath).Data;
        Assert.Equal("me@gmail.com", reloaded.GmailAddress);
        Assert.Equal("abcdefghijklmnop", reloaded.AppPassword);
        Assert.True(reloaded.HasGmail);
    }

    [Fact]
    public void SetGmail_RejectsAPasswordThatIsNotSixteenLetters()
    {
        var vault = new CredentialVaultService(TempVault());
        Assert.Throws<ArgumentException>(() => vault.SetGmail("me@gmail.com", "short"));
    }

    [Fact]
    public void Overview_CountsUnreadAndListsLatest()
    {
        var snapshot = new MailSnapshot(2, new List<MailPreview>
        {
            new("1", "Ann <ann@x.com>", "Hello", DateTimeOffset.UtcNow, true, ""),
            new("2", "Bob <bob@x.com>", "Lunch?", DateTimeOffset.UtcNow, true, ""),
        }, DateTimeOffset.UtcNow);
        var text = MailOverview.Summarize(snapshot);
        Assert.StartsWith("2 unread messages.", text);
        Assert.Contains("Hello from Ann <ann@x.com>", text);
    }

    [Fact]
    public void Overview_ExtractsAgendaItemsFromSubjectsAndSnippets()
    {
        var previews = new List<MailPreview>
        {
            new("1", "Prof", "Assignment 2 due Friday", DateTimeOffset.UtcNow, true, ""),
            new("2", "Shop", "Your order shipped", DateTimeOffset.UtcNow, true, "arrives soon"),
            new("3", "Club", "Weekly news", DateTimeOffset.UtcNow, true, "Team meeting moved to 5 Dec"),
        };
        var agenda = MailOverview.ExtractAgenda(previews);
        Assert.Equal(new[] { "Assignment 2 due Friday", "Weekly news" }, agenda);
    }

    [Fact]
    public void Agenda_MatchesWholeWordsOnly()
    {
        var previews = new List<MailPreview> { new("1", "A", "The package was issued", DateTimeOffset.UtcNow, true, "") };
        Assert.Empty(MailOverview.ExtractAgenda(previews));
    }

    [Fact]
    public void Overview_WithNoSnapshotSaysNotSynced()
    {
        Assert.Equal("Mail is not synced yet.", MailOverview.Summarize(null));
    }
}
