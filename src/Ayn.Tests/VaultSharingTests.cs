using System;
using System.IO;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// The user's vault must be one shared instance. Settings saves a connection, and the Gmail service and the dock read
/// it; a separate copy per access made "not connected" show while Settings said connected.
/// </summary>
public class VaultSharingTests
{
    [Fact]
    public void ForUser_ReturnsTheSameInstanceEveryTime()
    {
        Assert.Same(CredentialVaultService.ForUser, CredentialVaultService.ForUser);
    }

    [Fact]
    public void ASaveThroughOneReference_IsVisibleThroughAnother()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ayn-vault-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "vault.dat");
            var settings = new CredentialVaultService(path);
            var service = new CredentialVaultService(path);
            Assert.False(service.Data.HasCalendar);

            settings.SetCalendar("https://calendar.example.test/private/basic.ics");

            Assert.True(new CredentialVaultService(path).Data.HasCalendar);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }
    }

    [Theory]
    [InlineData("https://calendar.example.test/private-token/basic.ics", "https://calendar.example.test/…/basic.ics")]
    [InlineData("https://calendar.google.com/calendar/ical/abc%40group/private-xyz/basic.ics", "https://calendar.google.com/…/basic.ics")]
    public void CalendarLinkMask_HidesTheSecretPath(string url, string expected)
    {
        var masked = CalendarLinkMask.Mask(url);
        Assert.Equal(expected, masked);
        Assert.DoesNotContain("private", masked);
    }

    [Fact]
    public void CalendarLinkMask_HidesANonUrlCompletely()
    {
        Assert.Equal("Saved calendar address (hidden)", CalendarLinkMask.Mask("secret-without-scheme"));
        Assert.Equal("", CalendarLinkMask.Mask("  "));
    }
}

/// <summary>Every Gmail status message comes from one place, so the pill, the Mail tab and the chat agree.</summary>
public class GmailStatusTextTests
{
    [Theory]
    [InlineData(true, "Connected")]
    [InlineData(false, "Not connected")]
    public void Pill_FollowsWhetherGmailIsConfigured(bool configured, string expected)
    {
        Assert.Equal(expected, GmailStatusText.Pill(configured));
    }

    [Fact]
    public void NotConnectedMessage_PointsToSettings()
    {
        Assert.Contains("Settings → Mail", GmailStatusText.NotConnected);
        Assert.StartsWith("Gmail is not connected", GmailStatusText.NotConnectedShort);
    }
}
