using System.Security.Cryptography;

namespace Ayn.Agent.Models;

/// <summary>File checks shared by the installer and the importer.</summary>
public static class ModelFiles
{
    /// <summary>Streams the file and returns its SHA-256 as 64 lowercase hex characters. Memory use does not grow with file size.</summary>
    public static async Task<string> Sha256HexAsync(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: true);
        var hash = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>True when the file starts with the GGUF magic bytes. This does not prove the rest of the file is valid.</summary>
    public static async Task<bool> HasGgufHeaderAsync(string path, CancellationToken ct)
    {
        var header = new byte[4];
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 16, useAsync: true);
        int read = 0;
        while (read < header.Length)
        {
            int n = await stream.ReadAsync(header.AsMemory(read, header.Length - read), ct).ConfigureAwait(false);
            if (n == 0) break;
            read += n;
        }
        return read == 4 && header[0] == (byte)'G' && header[1] == (byte)'G' && header[2] == (byte)'U' && header[3] == (byte)'F';
    }

    /// <summary>True when the text is a 64-character hex SHA-256 value.</summary>
    public static bool IsSha256Hex(string? value) =>
        value is { Length: 64 } && value.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'));
}
