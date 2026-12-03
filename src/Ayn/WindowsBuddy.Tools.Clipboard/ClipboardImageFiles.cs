using System;
using System.IO;
using WindowsBuddy.Extras;

namespace WindowsBuddy.Tools.Clipboard;

/// <summary>
/// Clipboard screenshots and copied images can hold passwords or private content, so they are stored encrypted
/// (DPAPI, per Windows user). Readers get plain PNG bytes back; an unencrypted file from an older version is
/// encrypted the first time it is read, and every file in the image folder is encrypted once at startup.
/// </summary>
internal static class ClipboardImageFiles
{
    /// <summary>Returns the PNG bytes of a stored image, decrypting it. Throws if the file is missing or damaged.</summary>
    public static byte[] ReadPng(string path)
    {
        var (bytes, wasPlainText) = ProtectedFile.ReadAllBytes(path);
        if (wasPlainText) ProtectedFile.WriteAllBytes(path, bytes);
        return bytes;
    }

    /// <summary>Stores PNG bytes encrypted.</summary>
    public static void WritePng(string path, byte[] png) => ProtectedFile.WriteAllBytes(path, png);

    /// <summary>
    /// Writes a plain PNG copy to a location the user chose (save dialog, or the temporary file used for drag and drop).
    /// That copy is unencrypted by design, because another program has to open it.
    /// </summary>
    public static void ExportPlainCopy(string storedPath, string destination)
    {
        File.WriteAllBytes(destination, ReadPng(storedPath));
    }

    /// <summary>Encrypts every image in the folder that is still plain PNG from an older version.</summary>
    public static void MigrateFolder(string directory)
    {
        try
        {
            if (!Directory.Exists(directory)) return;
            foreach (var file in Directory.EnumerateFiles(directory, "*.png"))
            {
                try { ReadPng(file); }
                catch { }
            }
        }
        catch { }
    }
}
