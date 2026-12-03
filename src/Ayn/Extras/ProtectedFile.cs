using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace WindowsBuddy.Extras;

/// <summary>
/// Stores private data on disk encrypted with DPAPI for the current Windows user, so another account or a copied
/// file can't read it. Files start with a short header so a plain-text file from an older version is recognised
/// and can be migrated instead of being mistaken for encrypted data.
/// </summary>
public static class ProtectedFile
{
    private static readonly byte[] Header = Encoding.ASCII.GetBytes("AYNENC1\n");
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Ayn.protected-file.v1");

    /// <summary>Encrypts and writes the file atomically (temp file, then move), so a crash never leaves half a file.</summary>
    public static void WriteAllBytes(string path, byte[] plain)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var sealedBytes = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
        var temp = path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(Header, 0, Header.Length);
            stream.Write(sealedBytes, 0, sealedBytes.Length);
        }
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>
    /// Reads the file and decrypts it. A file without the header is an older plain-text file: its bytes are returned
    /// as they are, so the caller can read it once and write it back encrypted.
    /// </summary>
    public static (byte[] Bytes, bool WasPlainText) ReadAllBytes(string path)
    {
        var raw = File.ReadAllBytes(path);
        if (!StartsWith(raw, Header)) return (raw, true);
        var sealedBytes = new byte[raw.Length - Header.Length];
        Buffer.BlockCopy(raw, Header.Length, sealedBytes, 0, sealedBytes.Length);
        return (ProtectedData.Unprotect(sealedBytes, Entropy, DataProtectionScope.CurrentUser), false);
    }

    private const string TextPrefix = "AYNENC1:";

    /// <summary>
    /// Encrypts text for a file that the shared persistence helper writes as text (so its temp and backup
    /// copies keep working). The result is the prefix plus base64 of the DPAPI blob.
    /// </summary>
    public static string EncryptText(string text)
    {
        var sealedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(text), Entropy, DataProtectionScope.CurrentUser);
        return TextPrefix + Convert.ToBase64String(sealedBytes);
    }

    /// <summary>
    /// Reverses <see cref="EncryptText"/>. Text without the prefix is an older plain-text file and is returned unchanged.
    /// </summary>
    public static string DecryptText(string stored)
    {
        if (stored == null || !stored.StartsWith(TextPrefix, StringComparison.Ordinal)) return stored;
        var sealedBytes = Convert.FromBase64String(stored.Substring(TextPrefix.Length));
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(sealedBytes, Entropy, DataProtectionScope.CurrentUser));
    }

    /// <summary>True when the stored text is in the encrypted form.</summary>
    public static bool IsEncryptedText(string stored) => stored != null && stored.StartsWith(TextPrefix, StringComparison.Ordinal);

    private static bool StartsWith(byte[] data, byte[] prefix)
    {
        if (data.Length < prefix.Length) return false;
        for (int i = 0; i < prefix.Length; i++)
            if (data[i] != prefix[i]) return false;
        return true;
    }
}
