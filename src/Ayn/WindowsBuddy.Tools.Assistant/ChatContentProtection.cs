using System;
using Ayn.Agent;
using WindowsBuddy.Extras;

namespace WindowsBuddy.Tools.Assistant;

/// <summary>
/// Encrypts assistant chat messages on disk with DPAPI for the current Windows user. A message that cannot be
/// decrypted (for example, the database was copied from another account) shows a short placeholder instead of
/// breaking the whole chat.
/// </summary>
internal sealed class ChatContentProtection : IContentProtection
{
    private const string Unreadable = "[This message can't be opened on this PC.]";

    public string Protect(string plain) => ProtectedFile.EncryptText(plain ?? string.Empty);

    public string Unprotect(string stored)
    {
        if (!ProtectedFile.IsEncryptedText(stored)) return stored ?? string.Empty;
        try
        {
            return ProtectedFile.DecryptText(stored);
        }
        catch (Exception)
        {
            return Unreadable;
        }
    }

    public bool IsProtected(string stored) => ProtectedFile.IsEncryptedText(stored);
}
