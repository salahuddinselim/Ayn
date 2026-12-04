using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WindowsBuddy.Core;
using WindowsBuddy.Services;

namespace WindowsBuddy.Extras;

/// <summary>
/// The only secrets Ayn keeps for the zero-OAuth connections. The JSON payload is encrypted with
/// Windows DPAPI for the current user before it touches disk. Nothing here is ever written to
/// settings.json, a log, or a UI debug string.
/// </summary>
public sealed class CredentialVault
{
    public string GmailAddress { get; set; } = "";
    public string AppPassword { get; set; } = "";
    public string CalendarIcsUrl { get; set; } = "";

    /// <summary>Optional 1-Click Pro Mode key (Composio). Quick Mode works without it.</summary>
    public string ComposioApiKey { get; set; } = "";

    public bool HasGmail => !string.IsNullOrWhiteSpace(GmailAddress) && AppPassword.Length > 0;
    public bool HasCalendar => !string.IsNullOrWhiteSpace(CalendarIcsUrl);
    public bool HasComposio => !string.IsNullOrWhiteSpace(ComposioApiKey);
}

/// <summary>
/// DPAPI-backed store at %LOCALAPPDATA%\Ayn\vault.dat. Pass an explicit path in tests so no
/// real user secret is touched.
/// </summary>
public sealed class CredentialVaultService
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Ayn.zero-oauth.vault.v1");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private readonly string _path;
    private CredentialVault _data;

    public CredentialVaultService(string path) => _path = path;

    // One shared instance. A new instance per access kept its own cached copy, so a connection saved in Settings
    // was invisible to the Gmail service and the dock ("Gmail is not connected" while Settings showed connected).
    private static readonly Lazy<CredentialVaultService> UserVault = new(() => new(Path.Combine(AppPaths.DataDir, "vault.dat")));

    public static CredentialVaultService ForUser => UserVault.Value;

    public string VaultPath => _path;

    /// <summary>In-memory copy. Call <see cref="Save"/> after changing it.</summary>
    public CredentialVault Data => _data ??= Load();

    public CredentialVault Load()
    {
        var empty = new CredentialVault();
        try
        {
            if (!File.Exists(_path)) return empty;
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(_path), Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<CredentialVault>(bytes, Json) ?? empty;
        }
        catch
        {
            // A vault from another Windows user, or a corrupted file, is treated as empty.
            return empty;
        }
    }

    public void Save()
    {
        try
        {
            var directory = System.IO.Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var plain = JsonSerializer.SerializeToUtf8Bytes(Data, Json);
            var protectedBytes = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(_path, protectedBytes);
        }
        catch (Exception ex)
        {
            TransactionLogger.Warn("Could not save the credential vault: " + ex.Message);
            throw;
        }
    }

    public void SetGmail(string address, string appPassword)
    {
        var normalizedAddress = GmailRules.NormalizeAddress(address);
        var password = GmailRules.NormalizeAppPassword(appPassword);
        // A Google App Password is 16 letters. Spaces from the "abcd efgh ijkl mnop" layout are already removed.
        if (!GmailRules.IsWellFormedAppPassword(password))
            throw new ArgumentException("A Google App Password is 16 letters long. Paste it as shown, spaces are fine.", nameof(appPassword));
        Data.GmailAddress = normalizedAddress;
        Data.AppPassword = password;
        Save();
    }

    public void ClearGmail()
    {
        Data.GmailAddress = "";
        Data.AppPassword = "";
        Save();
    }

    public void SetCalendar(string secretIcsUrl)
    {
        var url = (secretIcsUrl ?? "").Trim();
        if (url.Length > 0 &&
            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The calendar address must be an https:// URL.", nameof(secretIcsUrl));
        Data.CalendarIcsUrl = url;
        Save();
    }

    public void ClearCalendar()
    {
        Data.CalendarIcsUrl = "";
        Save();
    }

    /// <summary>Stores the optional Composio key inside the encrypted vault. Blank clears it.</summary>
    public void SetComposioKey(string apiKey)
    {
        var key = (apiKey ?? "").Trim();
        if (key.Length > 0 && key.Length < 8)
            throw new ArgumentException("That key looks too short to be a Composio API key.", nameof(apiKey));
        Data.ComposioApiKey = key;
        Save();
    }

    public void ClearComposioKey()
    {
        Data.ComposioApiKey = "";
        Save();
    }

    /// <summary>The Settings status line for the optional Composio key. Quick Mode needs nothing from this.</summary>
    public static string ComposioStatus(CredentialVault vault)
    {
        if (vault == null || !vault.HasComposio) return "Not set. Quick Mode works without it.";
        return "Saved · " + MaskKey(vault.ComposioApiKey);
    }

    /// <summary>Shows only the last four characters, for the Settings status line.</summary>
    public static string MaskKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        var k = key.Trim();
        return k.Length <= 4 ? "••••" : "••••" + k.Substring(k.Length - 4);
    }

    /// <summary>Never render the token itself; Settings uses this for the status line.</summary>
    public static string MaskAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address)) return "";
        var at = address.IndexOf('@');
        if (at <= 1) return "***";
        return address.Substring(0, 1) + "***" + address.Substring(at);
    }
}

/// <summary>Shows a secret calendar link without its secret part: "https://host/…/basic.ics".</summary>
public static class CalendarLinkMask
{
    public static string Mask(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        var trimmed = url.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
        {
            return "Saved calendar address (hidden)";
        }
        var file = uri.Segments.Length > 0 ? uri.Segments[^1].Trim('/') : "";
        return uri.Scheme + "://" + uri.Host + "/…/" + (file.Length > 0 ? file : "calendar");
    }
}
