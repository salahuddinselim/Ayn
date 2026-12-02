using System;
using System.Linq;

namespace WindowsBuddy.Extras;

/// <summary>
/// Pure Gmail connection rules: input normalization, server settings, and the message shown when Google
/// rejects the login. No network or UI here, so it is unit-tested directly.
/// </summary>
public static class GmailRules
{
    public const string ImapHost = "imap.gmail.com";
    public const int ImapPort = 993;
    public const string SmtpHost = "smtp.gmail.com";
    public const int SmtpPort = 587;

    /// <summary>Trims and lowercases the address. Gmail addresses are case-insensitive.</summary>
    public static string NormalizeAddress(string email) => (email ?? "").Trim().ToLowerInvariant();

    /// <summary>
    /// Removes every whitespace character. Google shows the App Password in groups of four
    /// ("abcd efgh ijkl mnop"), and users paste it with the spaces.
    /// </summary>
    public static string NormalizeAppPassword(string password) =>
        new string((password ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());

    /// <summary>True when the normalized password is the 16 letters Google issues.</summary>
    public static bool IsWellFormedAppPassword(string normalized) =>
        normalized.Length == 16 && normalized.All(char.IsLetter);

    /// <summary>
    /// Turns a login failure into an instruction the user can act on. Unknown errors keep their text, so the
    /// real cause is never hidden.
    /// </summary>
    public static string FriendlyError(Exception ex)
    {
        var text = ex?.Message ?? "";
        var lower = text.ToLowerInvariant();
        if (lower.Contains("application-specific password") || lower.Contains("authenticationfailed") ||
            lower.Contains("invalid credentials") || lower.Contains("username and password not accepted") ||
            lower.Contains("535"))
        {
            return "Google rejected the login. Use a 16-character App Password from myaccount.google.com/apppasswords " +
                   "(2-Step Verification must be on), and the full Gmail address. Your normal Google password does not work here.";
        }
        if (lower.Contains("timed out") || lower.Contains("could not connect") || lower.Contains("no such host"))
        {
            return "Could not reach Gmail. Check your internet connection, then try again. (" + text + ")";
        }
        return text.Length == 0 ? "Gmail connection failed." : text;
    }
}
