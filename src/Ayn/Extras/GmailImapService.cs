using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    public MailSnapshot Cached
    {
        get
        {
            if (_snapshot != null) return _snapshot;
            try
            {
                if (File.Exists(_cachePath))
                    _snapshot = JsonSerializer.Deserialize<MailSnapshot>(File.ReadAllText(_cachePath), Json);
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

    /// <summary>Optional SMTP send/reply. The password is read from the vault, never from settings.</summary>
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        var vault = _vault.Data;
        if (!vault.HasGmail) throw new InvalidOperationException("Gmail is not connected.");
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
        if (!vault.HasGmail) throw new InvalidOperationException("Gmail is not connected.");
        using var client = new ImapClient();
        await client.ConnectAsync(ImapHost, ImapPort, SecureSocketOptions.SslOnConnect, ct);
        await client.AuthenticateAsync(vault.GmailAddress, vault.AppPassword, ct);
        try
        {
            var inbox = client.Inbox;
            await inbox.OpenAsync(FolderAccess.ReadOnly, ct);
            var items = MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope |
                        MessageSummaryItems.Flags | MessageSummaryItems.PreviewText;
            int unread;
            IList<IMessageSummary> summaries;
            try
            {
                var unreadIds = await inbox.SearchAsync(SearchQuery.NotSeen, ct);
                unread = unreadIds.Count;
                summaries = unreadIds.Count > 0
                    ? await inbox.FetchAsync(unreadIds.Take(DefaultFetchCount).ToList(), items, ct)
                    : Array.Empty<IMessageSummary>();
            }
            catch
            {
                // Some servers reject SEARCH; fall back to the newest headers.
                summaries = await inbox.FetchAsync(Math.Max(0, inbox.Count - DefaultFetchCount), -1, items, ct);
                unread = summaries.Count(s => s.Flags?.HasFlag(MessageFlags.Seen) != true);
            }
            var previews = summaries.Select(ToPreview).ToList();
            if (previews.Count < DefaultFetchCount)
            {
                var existing = new HashSet<string>(previews.Select(p => p.Id));
                var rest = await inbox.FetchAsync(Math.Max(0, inbox.Count - DefaultFetchCount), -1, items, ct);
                foreach (var extra in rest)
                {
                    var preview = ToPreview(extra);
                    if (existing.Add(preview.Id)) previews.Add(preview);
                }
            }
            return new MailSnapshot(unread,
                previews.OrderByDescending(p => p.Date).Take(DefaultFetchCount).ToList(),
                DateTimeOffset.UtcNow);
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
            File.WriteAllText(_cachePath, JsonSerializer.Serialize(snapshot, Json));
        }
        catch (Exception ex) { TransactionLogger.Warn("Mail cache write failed: " + ex.Message); }
    }

    private static string SafeMessage(Exception ex)
    {
        var text = ex.Message;
        return text.Length > 180 ? text.Substring(0, 180) + "…" : text;
    }
}
