using System;
using System.IO;
using System.Threading.Tasks;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

/// <summary>The Test &amp; Connect path: credentials are stored only after Google accepts them.</summary>
public class GmailConnectTests : IDisposable
{
    private static readonly MailSnapshot Inbox = new(2, Array.Empty<MailPreview>(), DateTimeOffset.Now);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ayn-gmail-" + Guid.NewGuid().ToString("N"));

    public GmailConnectTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    private CredentialVaultService Vault() => new(Path.Combine(_dir, "vault.dat"));

    private GmailImapService Service(CredentialVaultService vault) =>
        new(vault, Path.Combine(_dir, "mail-cache.json"));

    [Fact]
    public async Task RejectedPassword_IsNotSaved_AndSaysWhatToDo()
    {
        var vault = Vault();
        var svc = Service(vault);
        svc.CredentialFetcher = (_, _, _) => throw new InvalidOperationException("Invalid credentials (Failure)");

        var result = await svc.TestAsync("me@gmail.com", "abcdefghijklmnop");

        Assert.False(result.Success);
        Assert.Contains("Google rejected the login", result.Message);
        Assert.False(vault.Data.HasGmail);
        Assert.False(svc.IsConfigured);
    }

    [Fact]
    public async Task RejectedPassword_KeepsTheWorkingOneAlreadySaved()
    {
        var vault = Vault();
        vault.SetGmail("me@gmail.com", "abcdefghijklmnop");
        var svc = Service(vault);
        svc.CredentialFetcher = (_, _, _) => throw new InvalidOperationException("Invalid credentials (Failure)");

        var result = await svc.TestAsync("me@gmail.com", "zyxwvutsrqponmlk");

        Assert.False(result.Success);
        Assert.Equal("abcdefghijklmnop", vault.Data.AppPassword);
        Assert.Equal("me@gmail.com", vault.Data.GmailAddress);
    }

    [Fact]
    public async Task AcceptedPassword_IsSaved_WithSpacesAndCaseNormalized()
    {
        var vault = Vault();
        string seenPassword = null;
        var svc = Service(vault);
        svc.CredentialFetcher = (_, p, _) =>
        {
            seenPassword = p;
            return Task.FromResult(Inbox);
        };

        var result = await svc.TestAsync(" Me@Gmail.com ", "abcd efgh ijkl mnop");

        Assert.True(result.Success);
        Assert.Equal("abcdefghijklmnop", seenPassword);
        Assert.Equal("me@gmail.com", vault.Data.GmailAddress);
        Assert.Equal("abcdefghijklmnop", vault.Data.AppPassword);
        Assert.True(svc.IsConfigured);
    }

    [Fact]
    public async Task Disconnect_RemovesPassword_AndTheCachedMail()
    {
        var vault = Vault();
        var svc = Service(vault);
        svc.CredentialFetcher = (_, _, _) => Task.FromResult(Inbox);
        await svc.TestAsync("me@gmail.com", "abcdefghijklmnop");
        Assert.True(File.Exists(Path.Combine(_dir, "mail-cache.json")));

        svc.Disconnect();

        Assert.False(svc.IsConfigured);
        Assert.False(new CredentialVaultService(Path.Combine(_dir, "vault.dat")).Data.HasGmail);
        Assert.False(File.Exists(Path.Combine(_dir, "mail-cache.json")));
        Assert.Equal(0, svc.Cached.Unread);
        Assert.Empty(svc.Cached.Latest);
    }

    [Fact]
    public async Task MalformedPassword_IsRejectedBeforeAnyLoginAttempt()
    {
        var called = false;
        var vault = Vault();
        var svc = Service(vault);
        svc.CredentialFetcher = (_, _, _) =>
        {
            called = true;
            return Task.FromResult(Inbox);
        };

        var result = await svc.TestAsync("me@gmail.com", "short");

        Assert.False(result.Success);
        Assert.Contains("16 letters", result.Message);
        Assert.False(called);
        Assert.False(vault.Data.HasGmail);
    }

    [Fact]
    public async Task AddressWithoutAtSign_IsRejectedBeforeAnyLoginAttempt()
    {
        var called = false;
        var svc = Service(Vault());
        svc.CredentialFetcher = (_, _, _) =>
        {
            called = true;
            return Task.FromResult(Inbox);
        };

        var result = await svc.TestAsync("not-an-address", "abcdefghijklmnop");

        Assert.False(result.Success);
        Assert.False(called);
    }
}
