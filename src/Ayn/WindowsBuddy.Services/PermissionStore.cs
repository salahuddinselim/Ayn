using System;
using System.IO;
using System.Text.Json;

namespace WindowsBuddy.Services;

/// <summary>
/// The user's permission choices, stored only on this PC in AppData\Local\Ayn\permissions.json.
/// Every background feature checks its flag here before it starts. Everything is off until the user turns it on.
/// </summary>
public sealed class PermissionFlags
{
    /// <summary>Full-PC screen time from boot to shutdown (event log and power events). Off by default.</summary>
    public bool SystemScreenTime { get; set; }

    /// <summary>Microphone push-to-talk. Reserved for the voice feature; off by default.</summary>
    public bool Microphone { get; set; }

    /// <summary>Mail and calendar connections. Off by default.</summary>
    public bool PersonalIntegrations { get; set; }

    /// <summary>Claude Code / OpenCode permission prompts shown in Ayn. Off by default.</summary>
    public bool AgentBridge { get; set; }
}

public static class PermissionStore
{
    private static readonly object Gate = new();
    private static PermissionFlags _current;

    public static event Action Changed;

    public static string Path => System.IO.Path.Combine(AppPaths.DataDir, "permissions.json");

    public static PermissionFlags Current
    {
        get
        {
            lock (Gate)
            {
                return _current ??= Load();
            }
        }
    }

    public static bool Allows(Func<PermissionFlags, bool> flag) => flag(Current);

    public static void Update(Action<PermissionFlags> change)
    {
        lock (Gate)
        {
            change(Current);
            Save(_current);
        }
        Changed?.Invoke();
    }

    private static PermissionFlags Load()
    {
        try
        {
            if (File.Exists(Path))
            {
                return JsonSerializer.Deserialize<PermissionFlags>(File.ReadAllText(Path)) ?? new PermissionFlags();
            }
        }
        catch
        {
            // A damaged file must never grant access: fall back to everything off.
        }
        return new PermissionFlags();
    }

    private static void Save(PermissionFlags flags)
    {
        Directory.CreateDirectory(AppPaths.DataDir);
        File.WriteAllText(Path, JsonSerializer.Serialize(flags, new JsonSerializerOptions { WriteIndented = true }));
    }
}
