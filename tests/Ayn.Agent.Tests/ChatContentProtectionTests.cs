using System.Linq;
using Ayn.Agent;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Ayn.Agent.Tests;

public sealed class ChatContentProtectionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "AynChatProtect", Guid.NewGuid().ToString("N"));
    private string DbPath => Path.Combine(_dir, "chat.db");

    public ChatContentProtectionTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    /// <summary>A stand-in for the DPAPI protection: visibly different on disk, reversible.</summary>
    private sealed class Reversible : IContentProtection
    {
        public string Protect(string plain) => "ENC:" + new string(plain.Reverse().ToArray());
        public string Unprotect(string stored) => stored.StartsWith("ENC:") ? new string(stored.Substring(4).Reverse().ToArray()) : stored;
        public bool IsProtected(string stored) => stored.StartsWith("ENC:");
    }

    [Fact]
    public void Message_text_is_not_stored_in_plain_text_and_reads_back_intact()
    {
        using var store = new ChatStore(DbPath);
        store.UseProtection(new Reversible());
        var conv = store.CreateConversation();

        store.AppendMessage(conv, "m1", "user", "my bank pin is 4321");

        Assert.DoesNotContain("4321", RawContent("m1"));
        Assert.Equal("my bank pin is 4321", store.LoadMessages(conv, 10)[0].Content);
    }

    [Fact]
    public void Plain_messages_from_before_are_encrypted_by_the_migration()
    {
        string conv;
        using (var plain = new ChatStore(DbPath))
        {
            conv = plain.CreateConversation();
            plain.AppendMessage(conv, "old1", "user", "old secret");
        }
        using var store = new ChatStore(DbPath);
        store.UseProtection(new Reversible());

        Assert.Equal(1, store.ProtectLegacyMessages());
        Assert.DoesNotContain("old secret", RawContent("old1"));
        Assert.Equal("old secret", store.LoadMessages(conv, 10)[0].Content);
        Assert.Equal(0, store.ProtectLegacyMessages());
    }

    [Fact]
    public void After_migration_the_plain_text_is_gone_from_the_database_and_its_write_ahead_log()
    {
        string conv;
        using (var plain = new ChatStore(DbPath))
        {
            conv = plain.CreateConversation();
            plain.AppendMessage(conv, "wal1", "user", "wal secret phrase");
        }
        using (var store = new ChatStore(DbPath))
        {
            store.UseProtection(new Reversible());
            store.ProtectLegacyMessages();
        }

        foreach (var file in new[] { DbPath, DbPath + "-wal" })
        {
            if (!File.Exists(file)) continue;
            using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var ms = new MemoryStream();
            fs.CopyTo(ms);
            var text = System.Text.Encoding.ASCII.GetString(ms.ToArray());
            Assert.DoesNotContain("wal secret phrase", text);
        }
    }

    private string RawContent(string messageId)
    {
        using var db = new SqliteConnection($"Data Source={DbPath}");
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT content FROM messages WHERE id=$id;";
        cmd.Parameters.AddWithValue("$id", messageId);
        return (string)cmd.ExecuteScalar()!;
    }
}
