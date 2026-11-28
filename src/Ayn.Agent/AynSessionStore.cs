using Microsoft.Data.Sqlite;

namespace Ayn.Agent;

public sealed record SessionTurn(int Index, string Role, string Content, DateTimeOffset At);

/// <summary>
/// SQLite FTS5-backed session memory. All text passes through
/// <see cref="SensitiveDataGate"/> before it reaches the index.
/// </summary>
public sealed class AynSessionStore : IDisposable
{
    public const int CompactionAfterTurns = 12;

    private readonly SqliteConnection _connection;
    private bool _disposed;

    public AynSessionStore(string databasePath)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        _connection = new SqliteConnection($"Data Source={databasePath}");
        _connection.Open();
        Execute("PRAGMA journal_mode=WAL;");
        Execute("CREATE TABLE IF NOT EXISTS turns (session TEXT NOT NULL, idx INTEGER NOT NULL, role TEXT NOT NULL, content TEXT NOT NULL, at TEXT NOT NULL, PRIMARY KEY(session, idx));");
        Execute("CREATE VIRTUAL TABLE IF NOT EXISTS turns_fts USING fts5(content, session UNINDEXED, idx UNINDEXED, tokenize='unicode61');");
    }

    public void Append(string sessionId, string role, string content, DateTimeOffset? at = null)
    {
        var safe = SensitiveDataGate.SanitizeForContext(content);
        var timestamp = (at ?? DateTimeOffset.UtcNow).ToString("O");
        using var tx = _connection.BeginTransaction();
        var index = NextIndex(sessionId);
        Execute("INSERT INTO turns(session,idx,role,content,at) VALUES($s,$i,$r,$c,$a);", tx,
            ("$s", sessionId), ("$i", index), ("$r", role), ("$c", safe), ("$a", timestamp));
        Execute("INSERT INTO turns_fts(content,session,idx) VALUES($c,$s,$i);", tx,
            ("$c", safe), ("$s", sessionId), ("$i", index));
        tx.Commit();
    }

    public IReadOnlyList<SessionTurn> Recent(string sessionId, int count = 8)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT idx,role,content,at FROM turns WHERE session=$s ORDER BY idx DESC LIMIT $n;";
        command.Parameters.AddWithValue("$s", sessionId);
        command.Parameters.AddWithValue("$n", count);
        using var reader = command.ExecuteReader();
        var result = new List<SessionTurn>();
        while (reader.Read())
            result.Add(new SessionTurn(reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                DateTimeOffset.Parse(reader.GetString(3))));
        result.Reverse();
        return result;
    }

    public IReadOnlyList<SessionTurn> Search(string query, int count = 8)
    {
        if (SensitiveDataGate.IsSensitive(query)) return Array.Empty<SessionTurn>();
        using var command = _connection.CreateCommand();
        command.CommandText =
            "SELECT t.idx,t.role,t.content,t.at FROM turns_fts f JOIN turns t ON t.session=f.session AND t.idx=f.idx " +
            "WHERE turns_fts MATCH $q ORDER BY f.rowid DESC LIMIT $n;";
        command.Parameters.AddWithValue("$q", query);
        command.Parameters.AddWithValue("$n", count);
        using var reader = command.ExecuteReader();
        var result = new List<SessionTurn>();
        while (reader.Read())
            result.Add(new SessionTurn(reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                DateTimeOffset.Parse(reader.GetString(3))));
        return result;
    }

    public bool CompactIfNeeded(string sessionId)
    {
        if (NextIndex(sessionId) < CompactionAfterTurns) return false;
        var keepTurns = Recent(sessionId, 6);
        using var tx = _connection.BeginTransaction();
        Execute("DELETE FROM turns WHERE session=$s;", tx, ("$s", sessionId));
        Execute("DELETE FROM turns_fts WHERE session=$s;", tx, ("$s", sessionId));
        foreach (var turn in keepTurns)
        {
            Execute("INSERT INTO turns(session,idx,role,content,at) VALUES($s,$i,$r,$c,$a);", tx,
                ("$s", sessionId), ("$i", turn.Index), ("$r", turn.Role), ("$c", turn.Content),
                ("$a", turn.At.ToString("O")));
            Execute("INSERT INTO turns_fts(content,session,idx) VALUES($c,$s,$i);", tx,
                ("$c", turn.Content), ("$s", sessionId), ("$i", turn.Index));
        }
        tx.Commit();
        return true;
    }

    private int NextIndex(string sessionId)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT COALESCE(MAX(idx),-1)+1 FROM turns WHERE session=$s;";
        command.Parameters.AddWithValue("$s", sessionId);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private void Execute(string sql, SqliteTransaction? tx = null, params (string Name, object Value)[] parameters)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = tx;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _connection.Dispose();
    }
}
