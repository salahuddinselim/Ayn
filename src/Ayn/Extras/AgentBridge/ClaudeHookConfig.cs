using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WindowsBuddy.Extras.AgentBridge;

/// <summary>
/// Adds and removes Ayn's hook entries in Claude Code's settings file (~/.claude/settings.json).
/// Only entries whose command contains the " agent-hook " marker are ever touched. The user's own hooks
/// (for example Stop, SessionStart, PostToolUse) are preserved exactly. Every write is preceded by a backup.
/// </summary>
public static class ClaudeHookConfig
{
    public const string Marker = " agent-hook ";
    private const string PermissionEvent = "PermissionRequest";
    private const string NotifyEvent = "Notification";

    /// <summary>Settings file to edit. Defaults to the user profile; tests point it at a temp file.</summary>
    public static string SettingsPath { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "settings.json");

    /// <summary>Adds Ayn's hooks, keeping everything else. Returns the backup path, or null if there was no file yet.</summary>
    public static string Install(string exePath)
    {
        var root = LoadRoot(out bool existed);
        string backup = existed ? Backup() : null;
        var hooks = EnsureHooks(root);

        AddEntry(hooks, PermissionEvent, $"\"{exePath}\"{Marker}permission", timeout: 35, matcher: "*");
        AddEntry(hooks, NotifyEvent, $"\"{exePath}\"{Marker}notify", timeout: 5, matcher: "");

        Write(root);
        return backup;
    }

    /// <summary>Removes only Ayn's hook entries. The user's own hooks stay. Returns true if anything changed.</summary>
    public static bool Uninstall()
    {
        if (!File.Exists(SettingsPath)) return false;
        var root = LoadRoot(out _);
        if (root["hooks"] is not JsonObject hooks) return false;

        bool changed = false;
        foreach (var eventName in new[] { PermissionEvent, NotifyEvent })
        {
            if (hooks[eventName] is not JsonArray groups) continue;
            changed |= RemoveOwn(groups);
            if (groups.Count == 0) hooks.Remove(eventName);
        }
        if (hooks.Count == 0) root.Remove("hooks");
        if (changed)
        {
            Backup();
            Write(root);
        }
        return changed;
    }

    /// <summary>True when at least one Ayn hook is present in the settings file.</summary>
    public static bool IsInstalled()
    {
        if (!File.Exists(SettingsPath)) return false;
        try
        {
            var root = LoadRoot(out _);
            return root["hooks"] is JsonObject hooks && hooks.Any(e => e.Value is JsonArray g && g.ToJsonString().Contains(Marker));
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Copies the most recent backup over the settings file. Returns the restored backup name, or null.</summary>
    public static string RestoreLatestBackup()
    {
        var dir = Path.GetDirectoryName(SettingsPath)!;
        if (!Directory.Exists(dir)) return null;
        var latest = Directory.GetFiles(dir, "settings.json.ayn-backup-*")
            .OrderBy(f => f, StringComparer.Ordinal).LastOrDefault();
        if (latest == null) return null;
        File.Copy(latest, SettingsPath, overwrite: true);
        return Path.GetFileName(latest);
    }

    private static JsonObject LoadRoot(out bool existed)
    {
        existed = File.Exists(SettingsPath);
        if (!existed) return new JsonObject();
        // If the file is not valid JSON we throw, so a broken file is never overwritten.
        var node = JsonNode.Parse(File.ReadAllText(SettingsPath, Encoding.UTF8));
        return node as JsonObject ?? throw new InvalidDataException("Claude settings.json is not a JSON object.");
    }

    private static JsonObject EnsureHooks(JsonObject root)
    {
        if (root["hooks"] is JsonObject hooks) return hooks;
        hooks = new JsonObject();
        root["hooks"] = hooks;
        return hooks;
    }

    private static void AddEntry(JsonObject hooks, string eventName, string command, int timeout, string matcher)
    {
        var groups = hooks[eventName] as JsonArray ?? new JsonArray();
        RemoveOwn(groups); // never duplicate our own entries
        groups.Add(new JsonObject
        {
            ["matcher"] = matcher,
            ["hooks"] = new JsonArray
            {
                new JsonObject { ["type"] = "command", ["command"] = command, ["timeout"] = timeout }
            }
        });
        hooks[eventName] = groups;
    }

    /// <summary>Removes entries whose command carries the Ayn marker. Drops groups that become empty.</summary>
    private static bool RemoveOwn(JsonArray groups)
    {
        bool changed = false;
        for (int g = groups.Count - 1; g >= 0; g--)
        {
            if (groups[g] is not JsonObject group || group["hooks"] is not JsonArray items) continue;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var cmd = (items[i] as JsonObject)?["command"]?.GetValue<string>() ?? "";
                if (cmd.Contains(Marker, StringComparison.Ordinal))
                {
                    items.RemoveAt(i);
                    changed = true;
                }
            }
            if (items.Count == 0)
            {
                groups.RemoveAt(g);
                changed = true;
            }
        }
        return changed;
    }

    private static string Backup()
    {
        // Millisecond stamp plus a counter so two toggles in the same second never collide.
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmssfff");
        string path = SettingsPath + ".ayn-backup-" + stamp;
        for (int n = 1; File.Exists(path); n++)
        {
            path = SettingsPath + ".ayn-backup-" + stamp + "-" + n;
        }
        File.Copy(SettingsPath, path, overwrite: false);
        return path;
    }

    private static void Write(JsonObject root)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        var json = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(SettingsPath, json + Environment.NewLine, new UTF8Encoding(false));
    }
}
