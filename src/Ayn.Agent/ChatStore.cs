using Microsoft.Data.Sqlite;

namespace Ayn.Agent;

public sealed record ChatConversation(string Id, string Title, DateTimeOffset UpdatedAt);

public sealed record ChatMessage(string Id, string Role, string Content, string Status, DateTimeOffset CreatedAt);

/// <summary>
/// Local, durable conversation history for the chat UI. This is separate from
/// <see cref="AynSessionStore"/>, which is the agent's compacting context and is not a complete log.
/// Message text is stored as-is, never masked: the user's own chat is the user's data.
/// </summary>
/// <summary>Turns message text into stored form and back. The app supplies an encrypting one.</summary>
public interface IContentProtection
{
    string Protect(string plain);
    string Unprotect(string stored);
    bool IsProtected(string stored);
}

/// <summary>Stores text as it is. Used when no protection is set (tests and tools).</summary>
public sealed class PlainContent : IContentProtection
{
    public static readonly PlainContent Instance = new();
    public string Protect(string plain) => plain;
    public string Unprotect(string stored) => stored;
    public bool IsProtected(string stored) => false;
}

public sealed class ChatStore : IDisposable
{
    public const string DefaultTitle = "New chat";
    private readonly SqliteConnection _db;
    private IContentProtection _protection = PlainContent.Instance;

    /// <summary>
    /// Sets how message text is stored. Call before use. Chats saved earlier as plain text are then
    /// rewritten in protected form by <see cref="ProtectLegacyMessages"/>.
    /// </summary>
    public void UseProtection(IContentProtection protection) => _protection = protection ?? PlainContent.Instance;

    /// <summary>Encrypts every message that is still stored as plain text. Returns how many were rewritten.</summary>
    public int ProtectLegacyMessages()
    {
        var rows = new List<(string Id, string Content)>();
        using (var read = _db.CreateCommand())
        {
            read.CommandText = "SELECT id, content FROM messages;";
            using var reader = read.ExecuteReader();
            while (reader.Read())
            {
                var stored = reader.GetString(1);
                if (!_protection.IsProtected(stored)) rows.Add((reader.GetString(0), stored));
            }
        }
        int changed = 0;
        foreach (var (id, content) in rows)
        {
            using var update = _db.CreateCommand();
            update.CommandText = "UPDATE messages SET content=$t WHERE id=$id;";
            update.Parameters.AddWithValue("$t", _protection.Protect(content));
            update.Parameters.AddWithValue("$id", id);
            changed += update.ExecuteNonQuery();
        }
        // Old row versions (and an earlier build's plain-text copies) stay in the WAL until it is folded in.
        // This runs on every open, so stale plain text cannot linger after an update.
        Exec("PRAGMA wal_checkpoint(TRUNCATE);");
        Exec("VACUUM;");
        return changed;
    }

    public ChatStore(string databasePath)
    {
        var dir = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        _db = new SqliteConnection($"Data Source={databasePath}");
        _db.Open();
        Exec("PRAGMA foreign_keys = ON;");
        Exec("PRAGMA journal_mode = WAL;");
        Exec(@"
CREATE TABLE IF NOT EXISTS conversations(
    id TEXT PRIMARY KEY,
    title TEXT NOT NULL,
    created_at INTEGER NOT NULL,
    updated_at INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS messages(
    id TEXT PRIMARY KEY,
    conversation_id TEXT NOT NULL REFERENCES conversations(id) ON DELETE CASCADE,
    seq INTEGER NOT NULL,
    role TEXT NOT NULL CHECK (role IN ('user','assistant')),
    content TEXT NOT NULL,
    status TEXT NOT NULL,
    created_at INTEGER NOT NULL,
    UNIQUE (conversation_id, seq));
CREATE INDEX IF NOT EXISTS messages_by_conversation ON messages(conversation_id, seq);");
    }

    public string CreateConversation()
    {
        var id = Guid.NewGuid().ToString("N");
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "INSERT INTO conversations(id,title,created_at,updated_at) VALUES($id,$t,$n,$n);";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$t", DefaultTitle);
        cmd.Parameters.AddWithValue("$n", now);
        cmd.ExecuteNonQuery();
        return id;
    }

    public IReadOnlyList<ChatConversation> ListConversations(int limit = 200)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "SELECT id,title,updated_at FROM conversations ORDER BY updated_at DESC LIMIT $n;";
        cmd.Parameters.AddWithValue("$n", limit);
        var list = new List<ChatConversation>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            list.Add(new ChatConversation(reader.GetString(0), reader.GetString(1),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(2))));
        return list;
    }

    /// <summary>Appends a message. A repeated message id is ignored, so a retry cannot duplicate a message. Constraint violations (bad role, unknown conversation) throw.</summary>
    public void AppendMessage(string conversationId, string messageId, string role, string content,
        string status = "complete")
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        using var tx = _db.BeginTransaction();

        // Explicit duplicate check: INSERT OR IGNORE would also silently drop CHECK and FK violations.
        using (var exists = _db.CreateCommand())
        {
            exists.Transaction = tx;
            exists.CommandText = "SELECT 1 FROM messages WHERE id=$id;";
            exists.Parameters.AddWithValue("$id", messageId);
            if (exists.ExecuteScalar() is not null) { tx.Rollback(); return; }
        }

        long seq;
        using (var seqCmd = _db.CreateCommand())
        {
            seqCmd.Transaction = tx;
            seqCmd.CommandText = "SELECT COALESCE(MAX(seq),0)+1 FROM messages WHERE conversation_id=$c;";
            seqCmd.Parameters.AddWithValue("$c", conversationId);
            seq = (long)seqCmd.ExecuteScalar()!;
        }

        using (var insert = _db.CreateCommand())
        {
            insert.Transaction = tx;
            insert.CommandText =
                "INSERT INTO messages(id,conversation_id,seq,role,content,status,created_at) " +
                "VALUES($id,$c,$s,$r,$t,$st,$n);";
            insert.Parameters.AddWithValue("$id", messageId);
            insert.Parameters.AddWithValue("$c", conversationId);
            insert.Parameters.AddWithValue("$s", seq);
            insert.Parameters.AddWithValue("$r", role);
            insert.Parameters.AddWithValue("$t", _protection.Protect(content ?? string.Empty));
            insert.Parameters.AddWithValue("$st", status);
            insert.Parameters.AddWithValue("$n", now);
            insert.ExecuteNonQuery();
        }

        using (var touch = _db.CreateCommand())
        {
            touch.Transaction = tx;
            touch.CommandText = "UPDATE conversations SET updated_at=$n WHERE id=$c;";
            touch.Parameters.AddWithValue("$n", now);
            touch.Parameters.AddWithValue("$c", conversationId);
            touch.ExecuteNonQuery();
        }

        tx.Commit();
    }

    /// <summary>Returns the newest <paramref name="limit"/> messages, oldest first, so a long chat never loads whole.</summary>
    public IReadOnlyList<ChatMessage> LoadMessages(string conversationId, int limit)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText =
            "SELECT id,role,content,status,created_at FROM messages WHERE conversation_id=$c " +
            "ORDER BY seq DESC LIMIT $n;";
        cmd.Parameters.AddWithValue("$c", conversationId);
        cmd.Parameters.AddWithValue("$n", limit);
        var list = new List<ChatMessage>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            list.Add(new ChatMessage(reader.GetString(0), reader.GetString(1), _protection.Unprotect(reader.GetString(2)),
                reader.GetString(3), DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(4))));
        list.Reverse();
        return list;
    }

    public void SetStatus(string messageId, string status)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "UPDATE messages SET status=$s WHERE id=$id;";
        cmd.Parameters.AddWithValue("$s", status);
        cmd.Parameters.AddWithValue("$id", messageId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Deletes a conversation and its messages. Other conversations are untouched.</summary>
    public void DeleteConversation(string conversationId)
    {
        using var tx = _db.BeginTransaction();
        using (var del = _db.CreateCommand())
        {
            del.Transaction = tx;
            del.CommandText = "DELETE FROM messages WHERE conversation_id=$c; DELETE FROM conversations WHERE id=$c;";
            del.Parameters.AddWithValue("$c", conversationId);
            del.ExecuteNonQuery();
        }
        tx.Commit();
    }

    private void Exec(string sql)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    public void Dispose() => _db.Dispose();
}
