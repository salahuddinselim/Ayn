using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ayn.Agent;

/// <summary>One thing the user asked Ayn to remember about them.</summary>
public sealed record UserMemoryItem(string Id, string Text, DateTimeOffset CreatedUtc, DateTimeOffset UpdatedUtc);

/// <summary>
/// Local-first "learn about the user" memory. Items are saved only when the user states them (see
/// <see cref="UserMemoryIntent"/>) or edits them in Settings. The file lives on this PC and is never sent anywhere
/// except as a short summary in the assistant's context, and only while learning is enabled.
/// </summary>
public sealed class UserMemoryStore
{
    public const int MaxItems = 50;
    public const int MaxTextLength = 240;
    public const int MaxSummaryChars = 1200;

    private static readonly Regex SensitivePattern = new(
        @"(password|passcode|passwd|\bpin\b|api[\s_-]?key|secret|token|credit\s*card|card\s*number|\bcvv\b|\botp\b|social\s+security|\bssn\b|bank\s+account|iban|[\w.+-]+@[\w-]+\.[\w.]+|\d{9,})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly string _path;
    private readonly object _gate = new();
    private List<UserMemoryItem> _items = new();
    private bool _learningEnabled = true;

    public UserMemoryStore(string path)
    {
        _path = path ?? throw new ArgumentNullException(nameof(path));
        Load();
    }

    /// <summary>When false, nothing new is learned and nothing is sent to the assistant. Saved items stay on disk.</summary>
    public bool LearningEnabled
    {
        get { lock (_gate) return _learningEnabled; }
    }

    public void SetLearningEnabled(bool enabled)
    {
        lock (_gate)
        {
            _learningEnabled = enabled;
            Save();
        }
    }

    public IReadOnlyList<UserMemoryItem> List()
    {
        lock (_gate) return _items.ToList();
    }

    /// <summary>
    /// Saves a new item the user stated. Returns null when learning is paused, the text is empty, too long, looks
    /// sensitive, or is already saved. When the list is full, the least recently updated item is replaced.
    /// </summary>
    public UserMemoryItem Add(string text)
    {
        var clean = Normalize(text);
        if (clean is null) return null;
        lock (_gate)
        {
            if (!_learningEnabled) return null;
            if (_items.Any(i => string.Equals(i.Text, clean, StringComparison.OrdinalIgnoreCase))) return null;
            if (_items.Count >= MaxItems)
            {
                _items.Remove(_items.OrderBy(i => i.UpdatedUtc).First());
            }
            var now = DateTimeOffset.UtcNow;
            var item = new UserMemoryItem(Guid.NewGuid().ToString("N"), clean, now, now);
            _items.Add(item);
            Save();
            return item;
        }
    }

    /// <summary>Edits a saved item. Editing is an explicit user action, so it works even while learning is paused.</summary>
    public UserMemoryItem Update(string id, string text)
    {
        var clean = Normalize(text);
        if (clean is null) return null;
        lock (_gate)
        {
            int index = _items.FindIndex(i => i.Id == id);
            if (index < 0) return null;
            var updated = _items[index] with { Text = clean, UpdatedUtc = DateTimeOffset.UtcNow };
            _items[index] = updated;
            Save();
            return updated;
        }
    }

    public bool Delete(string id)
    {
        lock (_gate)
        {
            int removed = _items.RemoveAll(i => i.Id == id);
            if (removed == 0) return false;
            Save();
            return true;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _items.Clear();
            Save();
        }
    }

    /// <summary>
    /// The compact summary sent to the assistant, or null when learning is paused or nothing is saved.
    /// Capped at <see cref="MaxSummaryChars"/> so it never crowds out the conversation.
    /// </summary>
    public string BuildSummary()
    {
        lock (_gate)
        {
            if (!_learningEnabled || _items.Count == 0) return null;
            var sb = new StringBuilder("Saved facts the user asked you to remember about them (user-approved; use only when relevant):");
            foreach (var item in _items.OrderByDescending(i => i.UpdatedUtc))
            {
                var line = "\n- " + item.Text;
                if (sb.Length + line.Length > MaxSummaryChars) break;
                sb.Append(line);
            }
            return sb.ToString();
        }
    }

    /// <summary>Trims and checks text before it is saved. Returns null when it must not be stored.</summary>
    internal static string Normalize(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var clean = Regex.Replace(raw.Trim(), @"\s+", " ");
        if (clean.Length == 0 || clean.Length > MaxTextLength) return null;
        if (SensitivePattern.IsMatch(clean)) return null;
        return clean;
    }

    private void Load()
    {
        if (!File.Exists(_path)) return;
        try
        {
            var file = JsonSerializer.Deserialize<UserMemoryFile>(File.ReadAllText(_path, Encoding.UTF8));
            if (file is null) return;
            _learningEnabled = file.LearningEnabled;
            _items = (file.Items ?? new List<UserMemoryItem>()).Where(i => i is not null && !string.IsNullOrWhiteSpace(i.Text)).Take(MaxItems).ToList();
        }
        catch (Exception ex) when (ex is JsonException || ex is IOException || ex is NotSupportedException)
        {
            // Keep the unreadable file for inspection instead of silently overwriting it.
            try
            {
                File.Move(_path, _path + ".unreadable", overwrite: true);
            }
            catch (IOException)
            {
            }
            _items = new List<UserMemoryItem>();
        }
    }

    private void Save()
    {
        var folder = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        var temp = _path + ".tmp";
        var json = JsonSerializer.Serialize(new UserMemoryFile { LearningEnabled = _learningEnabled, Items = _items }, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(temp, json, Encoding.UTF8);
        File.Move(temp, _path, overwrite: true);
    }

    private sealed class UserMemoryFile
    {
        public bool LearningEnabled { get; set; } = true;
        public List<UserMemoryItem> Items { get; set; } = new();
    }
}

/// <summary>
/// Recognises the only ways a chat message changes memory: an explicit "remember that ..." / "forget ...",
/// and their Banglish forms ("mone rekho ...", "bhul jao ..."). Anything else is an ordinary message
/// and is not learned from. The user's own words are stored verbatim, never a translated version.
/// </summary>
public static class UserMemoryIntent
{
    private static readonly Regex RememberPattern = new(
        @"^\s*remember\s*(?::|that\s+)\s*(?<fact>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ForgetPattern = new(
        @"^\s*forget\s+(?:that\s+|about\s+)?(?<target>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex BanglishRememberPattern = new(
        @"^\s*(?:ami\s+)?(?:mone\s+rekho|monay\s+rekho|mone\s+rakhe|mone\s+rakhi)\s*(?:that\s+)?(?<fact>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex BanglishForgetPattern = new(
        @"^\s*(?:bhule?\s+jao|bhul\s+jadi|mone\s+theke\s+bad\s+deo)\s+(?<target>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// Handles a chat message that is a memory command. Returns false for ordinary messages (they go to the assistant).
    /// The reply is what Ayn says back in the chat.
    /// </summary>
    public static bool TryHandle(UserMemoryStore store, string text, out string reply)
    {
        reply = null;
        if (store is null || string.IsNullOrWhiteSpace(text)) return false;

        var remember = RememberPattern.Match(text);
        if (!remember.Success) remember = BanglishRememberPattern.Match(text);
        if (remember.Success) return Remember(store, remember.Groups["fact"].Value.Trim(), out reply);

        var forget = ForgetPattern.Match(text);
        if (!forget.Success) forget = BanglishForgetPattern.Match(text);
        if (forget.Success) return Forget(store, forget.Groups["target"].Value.Trim(), out reply);

        return false;
    }

    private static bool Remember(UserMemoryStore store, string fact, out string reply)
    {
        var saved = store.Add(fact);
        reply = saved is not null
            ? "Saved to your memory: " + saved.Text + ". You can edit or delete it in Settings → Assistant."
            : (store.LearningEnabled
                ? "I didn't save that. It is empty, too long, or looks like private data (a password, a PIN, a card or an account number, an email address)."
                : "Learning is paused, so I didn't save that. Turn it on in Settings → Assistant.");
        return true;
    }

    private static bool Forget(UserMemoryStore store, string target, out string reply)
    {
        var matches = store.List().Where(i => i.Text.IndexOf(target, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        if (matches.Count == 1 && store.Delete(matches[0].Id))
        {
            reply = "Deleted from your memory: " + matches[0].Text;
        }
        else if (matches.Count > 1)
        {
            reply = "More than one saved item matches \"" + target + "\". Delete it in Settings → Assistant instead.";
        }
        else
        {
            reply = "Nothing in your memory matches \"" + target + "\".";
        }
        return true;
    }
}
