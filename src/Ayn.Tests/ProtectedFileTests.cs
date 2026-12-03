using System;
using System.IO;
using System.Text;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

/// <summary>Private files are encrypted at rest, and an older plain-text file is migrated instead of misread.</summary>
public class ProtectedFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ayn-protected-" + Guid.NewGuid().ToString("N"));

    public ProtectedFileTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    [Fact]
    public void RoundTrip_ReturnsTheSameBytes_AndTheFileIsNotReadable()
    {
        var path = Path.Combine(_dir, "mail-cache.json");
        var secret = Encoding.UTF8.GetBytes("{\"Subject\":\"Your password reset code\"}");

        ProtectedFile.WriteAllBytes(path, secret);
        var (bytes, wasPlainText) = ProtectedFile.ReadAllBytes(path);

        Assert.False(wasPlainText);
        Assert.Equal(secret, bytes);
        var onDisk = File.ReadAllBytes(path);
        Assert.DoesNotContain("password reset", Encoding.UTF8.GetString(onDisk));
    }

    [Fact]
    public void PlainTextFromAnOlderVersion_IsReturnedAsIs_AndFlaggedForMigration()
    {
        var path = Path.Combine(_dir, "mail-cache.json");
        File.WriteAllText(path, "{\"Unread\":3}");

        var (bytes, wasPlainText) = ProtectedFile.ReadAllBytes(path);

        Assert.True(wasPlainText);
        Assert.Equal("{\"Unread\":3}", Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Text_RoundTrips_AndTheStoredFormIsNotPlainText()
    {
        var stored = ProtectedFile.EncryptText("[{\"Title\":\"bank pin 4321\"}]");

        Assert.True(ProtectedFile.IsEncryptedText(stored));
        Assert.DoesNotContain("bank pin", stored);
        Assert.Equal("[{\"Title\":\"bank pin 4321\"}]", ProtectedFile.DecryptText(stored));
    }

    [Fact]
    public void Text_OldPlainTextIsReturnedUnchanged_SoItCanBeMigrated()
    {
        const string legacy = "[{\"Title\":\"old note\"}]";

        Assert.False(ProtectedFile.IsEncryptedText(legacy));
        Assert.Equal(legacy, ProtectedFile.DecryptText(legacy));
    }

    [Fact]
    public void Write_ReplacesTheOldFile_WithoutLeavingATempFile()
    {
        var path = Path.Combine(_dir, "state.bin");
        ProtectedFile.WriteAllBytes(path, Encoding.UTF8.GetBytes("first"));
        ProtectedFile.WriteAllBytes(path, Encoding.UTF8.GetBytes("second"));

        Assert.Equal("second", Encoding.UTF8.GetString(ProtectedFile.ReadAllBytes(path).Bytes));
        Assert.False(File.Exists(path + ".tmp"));
    }
}
