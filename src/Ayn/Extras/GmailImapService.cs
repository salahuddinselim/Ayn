using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Search;
using MailKit.Security;
using MimeKit;
using WindowsBuddy.Core;
using WindowsBuddy.Services;

namespace WindowsBuddy.Extras;

/// <summary>One INBOX message shown by the notch and the assistant. No full body is stored.</summary>
public sealed record MailPreview(
    string Id, string From, string Subject, DateTimeOffset Date, bool IsUnread, string Snippet);

/// <summary>The shape cached in mail-cache.json so the UI can render instantly and offline.</summary>
public sealed record MailSnapshot(
    int Unread, IReadOnlyList<MailPreview> Latest, DateTimeOffset FetchedAt, bool FromCache = false);

/// <summary>Result of the Settings "Test &amp; Connect" button. Never contains the app password.</summary>
public sealed record MailConnectionTest(bool Success, string Message);

/// <summary>
/// Zero-OAuth Gmail access. IMAP/SMTP with a Google App Password held only in the DPAPI vault.
/// Polls every five minutes while the Personal integrations permission is on; every failure
/// falls back to the on-disk cache instead of clearing the UI.
/// </summary>
public sealed class GmailImapService
{
    public const int PollMinutes = 5;
    public const int DefaultFetchCount = 25;
    private const string ImapHost = "imap.gmail.com";
    private const int ImapPort = 993;
    private const string SmtpHost = "smtp.gmail.com";
    private const int SmtpPort = GmailRules.SmtpPort;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _cachePath;
    private readonly CredentialVaultService _vault;
    private Timer _timer;
    private MailSnapshot _snapshot;

    public static readonly GmailImapService Instance = new(CredentialVaultService.ForUser,
        Path.Combine(AppPaths.DataDir, "mail-cache.json"));

    public GmailImapService(CredentialVaultService vault, string cachePath)
    {
        _vault = vault ?? throw new ArgumentNullException(nameof(vault));
        _cachePath = cachePath;
    }

    /// <summary>Replaceable in tests so offline cache behaviour needs no network.</summary>
    public Func<CancellationToken, Task<MailSnapshot>> LiveFetcher { get; set; }

    /// <summary>Replaceable in tests: logs in with explicit credentials, so a bad password can be tested offline.</summary>
    public Func<string, string, CancellationToken, Task<MailSnapshot>> CredentialFetcher { get; set; }

    public MailSnapshot Cached
    {
        get
        {
            if (_snapshot != null) return _snapshot;
            try
            {
                if (File.Exists(_cachePath))
                {
                    var (bytes, wasPlainText) = ProtectedFile.ReadAllBytes(_cachePath);
                    _snapshot = JsonSerializer.Deserialize<MailSnapshot>(Encoding.UTF8.GetString(bytes), Json);
                    // An older version wrote this cache as plain JSON. Encrypt it now, once.
                    if (wasPlainText && _snapshot != null) ProtectedFile.WriteAllBytes(_cachePath, bytes);
                }
            }
            catch { }
            return _snapshot ?? new MailSnapshot(0, Array.Empty<MailPreview>(), DateTimeOffset.MinValue, true);
        }
    }

    public bool IsConfigured => _vault.Data.HasGmail;

    public void Start()
    {
        if (_timer != null) return;
        _timer = new Timer(async _ => await PollAsync(), null,
            TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(PollMinutes));
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private async Task PollAsync()
    {
        if (!PermissionStore.Current.PersonalIntegrations || !IsConfigured) return;
        try { await SyncAsync(true); }
        catch (Exception ex) { TransactionLogger.Warn("Gmail poll: " + ex.Message); }
    }

    /// <summary>
    /// Fetches live mail when possible. On any DNS/socket/auth failure the previous cache is
    /// returned with <see cref="MailSnapshot.FromCache"/> set, so the notch never goes blank.
    /// </summary>
    public async Task<MailSnapshot> SyncAsync(bool force = false, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (!force && !IsConfigured) return Cached;
            try
            {
                var live = await (LiveFetcher ?? FetchLiveAsync)(ct);
                _snapshot = live;
                SaveCache(live);
                return live;
            }
            catch (Exception ex)
            {
                TransactionLogger.Warn("Gmail sync fell back to cache: " + ex.Message);
                var cached = Cached;
                return cached with { FromCache = true };
            }
        }
        finally { _gate.Release(); }
    }

    /// <summary>Explicit "Sync Now" (and the Settings test button). Throws on failure.</summary>
    public async Task<MailConnectionTest> TestAsync(CancellationToken ct = default)
    {
        if (!IsConfigured) return new MailConnectionTest(false, "Add your Gmail address and App Password first.");
        try
        {
            var live = await FetchLiveAsync(ct);
            _snapshot = live;
            SaveCache(live);
            return new MailConnectionTest(true, $"Connected · {live.Unread} unread");
        }
        catch (Exception ex)
        {
            var friendly = GmailRules.FriendlyError(ex);
            TransactionLogger.Warn("Gmail connection test failed: " + SafeMessage(ex));
            return new MailConnectionTest(false, friendly);
        }
    }

    /// <summary>
    /// Tests a Gmail address and App Password before anything is stored. The credentials are saved only when
    /// Google accepts them, so a mistyped password never replaces a working one and never sits in the vault.
    /// </summary>
    /// <summary>Removes the App Password and the cached mail from this PC. Nothing is left to show or sync.</summary>
    public void Disconnect()
    {
        _vault.ClearGmail();
        _snapshot = null;
        try
        {
            if (File.Exists(_cachePath)) File.Delete(_cachePath);
        }
        catch (Exception ex)
        {
            TransactionLogger.Warn("Mail cache delete failed: " + ex.Message);
        }
    }

    public async Task<MailConnectionTest> TestAsync(string address, string appPassword, CancellationToken ct = default)
    {
        var normalizedAddress = GmailRules.NormalizeAddress(address);
        var password = GmailRules.NormalizeAppPassword(appPassword);
        if (!normalizedAddress.Contains('@'))
            return new MailConnectionTest(false, "Enter the full Gmail address, for example name@gmail.com.");
        if (!GmailRules.IsWellFormedAppPassword(password))
            return new MailConnectionTest(false, "A Google App Password is 16 letters long. Paste it as shown, spaces are fine.");

        Func<string, string, CancellationToken, Task<MailSnapshot>> fetch =
            CredentialFetcher ?? ((a, p, c) => ConnectAndFetchAsync(a, p, c));
        try
        {
            var live = await fetch(normalizedAddress, password, ct);
            _vault.SetGmail(normalizedAddress, password);
            _snapshot = live;
            SaveCache(live);
            return new MailConnectionTest(true, $"Connected · {live.Unread} unread");
        }
        catch (Exception ex)
        {
            TransactionLogger.Warn("Gmail connection test failed: " + SafeMessage(ex));
            return new MailConnectionTest(false, GmailRules.FriendlyError(ex));
        }
    }

    /// <summary>Optional SMTP send/reply. The password is read from the vault, never from settings.</summary>
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        var vault = _vault.Data;
        if (!vault.HasGmail) throw new InvalidOperationException(GmailStatusText.NotConnectedShort);
        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(SmtpHost, SmtpPort, SecureSocketOptions.StartTls, ct);
        await smtp.AuthenticateAsync(vault.GmailAddress, vault.AppPassword, ct);
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(vault.GmailAddress, vault.GmailAddress));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject ?? "";
        message.Body = new TextPart("plain") { Text = body ?? "" };
        await smtp.SendAsync(message, ct);
        await smtp.DisconnectAsync(true, ct);
    }

    private async Task<MailSnapshot> FetchLiveAsync(CancellationToken ct)
    {
        var vault = _vault.Data;
        if (!vault.HasGmail) throw new InvalidOperationException(GmailStatusText.NotConnectedShort);
        return await ConnectAndFetchAsync(vault.GmailAddress, vault.AppPassword, ct);
    }

    /// <summary>Logs in with the given credentials and reads the inbox. Saves nothing.</summary>
    private async Task<MailSnapshot> ConnectAndFetchAsync(string address, string appPassword, CancellationToken ct)
    {
        using var client = new ImapClient();
        await client.ConnectAsync(ImapHost, ImapPort, SecureSocketOptions.SslOnConnect, ct);
        await client.AuthenticateAsync(address, appPassword, ct);
        try
        {
            var inbox = client.Inbox;
            await inbox.OpenAsync(FolderAccess.ReadOnly, ct);
            var items = MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope |
                        MessageSummaryItems.Flags | MessageSummaryItems.PreviewText;
            // The list is the newest messages in the inbox, read or unread, so today's mail is always included.
            // (Taking the first unread UIDs returned the oldest unread mail, which is why old messages showed up.)
            // The unread count comes from a separate search over the whole inbox.
            int unread;
            try
            {
                unread = (await inbox.SearchAsync(SearchQuery.NotSeen, ct)).Count;
            }
            catch
            {
                unread = -1; // Some servers reject SEARCH; counted from the newest headers below.
            }
            var summaries = await inbox.FetchAsync(Math.Max(0, inbox.Count - DefaultFetchCount), -1, items, ct);
            if (unread < 0) unread = summaries.Count(s => s.Flags?.HasFlag(MessageFlags.Seen) != true);
            var previews = summaries.Select(ToPreview)
                .OrderByDescending(p => p.Date)
                .Take(DefaultFetchCount)
                .ToList();
            return new MailSnapshot(unread, previews, DateTimeOffset.UtcNow);
        }
        finally
        {
            try { await client.DisconnectAsync(true, ct); } catch { }
        }
    }

    internal static MailPreview ToPreview(IMessageSummary summary)
    {
        var envelope = summary.Envelope;
        var from = envelope?.From?.ToString() ?? "(unknown sender)";
        var subject = string.IsNullOrWhiteSpace(envelope?.Subject) ? "(no subject)" : envelope.Subject;
        var snippet = summary.PreviewText ?? "";
        var date = summary.Date != default ? summary.Date : (envelope?.Date ?? DateTimeOffset.Now);
        bool unread = summary.Flags?.HasFlag(MessageFlags.Seen) != true;
        return new MailPreview(summary.UniqueId.ToString(), from, subject, date, unread, snippet);
    }

    private void SaveCache(MailSnapshot snapshot)
    {
        try
        {
            var directory = Path.GetDirectoryName(_cachePath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            // Mail subjects, senders and previews are private: encrypted with DPAPI, not plain JSON.
            ProtectedFile.WriteAllBytes(_cachePath, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot, Json)));
        }
        catch (Exception ex) { TransactionLogger.Warn("Mail cache write failed: " + ex.Message); }
    }

    private static string SafeMessage(Exception ex)
    {
        var text = ex.Message;
        return text.Length > 180 ? text.Substring(0, 180) + "…" : text;
    }
}

/// <summary>
/// The one set of Gmail status words, so the Mail tab, the chat and the Settings pill never disagree about whether
/// Gmail is connected. Whether it is connected comes from <see cref="CredentialVaultService.ForUser"/>, which every
/// caller shares.
/// </summary>
public static class GmailStatusText
{
    public const string NotConnected = "Gmail is not connected. Add your address and App Password in Settings → Mail.";

    public const string NotConnectedShort = "Gmail is not connected.";

    /// <summary>The Settings pill: "Connected" only when the address and App Password are both saved.</summary>
    public static string Pill(bool configured) => configured ? "Connected" : "Not connected";
}
