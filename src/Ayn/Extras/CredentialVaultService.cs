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

    public bool HasGmail => !string.IsNullOrWhiteSpace(GmailAddress) && AppPassword.Length > 0;
    public bool HasCalendar => !string.IsNullOrWhiteSpace(CalendarIcsUrl);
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

    public static CredentialVaultService ForUser => new(Path.Combine(AppPaths.DataDir, "vault.dat"));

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
        Data.GmailAddress = (address ?? "").Trim();
        var password = (appPassword ?? "").Trim().Replace(" ", "");
        Data.AppPassword = password;
        // A 16-character Google App Password is shown as four groups of four in the UI.
        if (password.Length != 16)
            throw new ArgumentException("A Google App Password is 16 characters long.", nameof(appPassword));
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

    /// <summary>Never render the token itself; Settings uses this for the status line.</summary>
    public static string MaskAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address)) return "";
        var at = address.IndexOf('@');
        if (at <= 1) return "***";
        return address.Substring(0, 1) + "***" + address.Substring(at);
    }
}
