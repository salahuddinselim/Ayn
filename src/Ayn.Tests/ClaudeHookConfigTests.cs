using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using WindowsBuddy.Extras.AgentBridge;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Exercises ClaudeHookConfig against a temp settings file, never the real ~/.claude/settings.json.
/// </summary>
public sealed class ClaudeHookConfigTests : IDisposable
{
    private readonly string _dir;
    private readonly string _original;
    private const string ExePath = @"C:\Users\test\AppData\Local\SabrWare\Ayn\Ayn.exe";

    public ClaudeHookConfigTests()
    {
        _original = ClaudeHookConfig.SettingsPath;
        _dir = Path.Combine(Path.GetTempPath(), "ayn-hook-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        ClaudeHookConfig.SettingsPath = Path.Combine(_dir, "settings.json");
    }

    public void Dispose()
    {
        ClaudeHookConfig.SettingsPath = _original;
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private string Settings => ClaudeHookConfig.SettingsPath;

    private static int CountAynCommands(JsonNode root)
    {
        var text = root.ToJsonString();
        return text.Split(ClaudeHookConfig.Marker).Length - 1;
    }

    [Fact]
    public void Install_into_missing_file_creates_both_hooks_and_no_backup()
    {
        var backup = ClaudeHookConfig.Install(ExePath);

        Assert.Null(backup);
        Assert.True(ClaudeHookConfig.IsInstalled());
        var root = JsonNode.Parse(File.ReadAllText(Settings));
        Assert.NotNull(root["hooks"]!["PermissionRequest"]);
        Assert.NotNull(root["hooks"]!["Notification"]);
        Assert.Equal(2, CountAynCommands(root));
    }

    [Fact]
    public void Install_keeps_the_users_own_hooks_and_makes_a_backup()
    {
        const string userJson = """
        {
          "model": "opus",
          "hooks": {
            "Stop": [ { "matcher": "", "hooks": [ { "type": "command", "command": "echo done" } ] } ],
            "PostToolUse": [ { "matcher": "Edit", "hooks": [ { "type": "command", "command": "lint.cmd" } ] } ]
          }
        }
        """;
        File.WriteAllText(Settings, userJson);

        var backup = ClaudeHookConfig.Install(ExePath);

        Assert.NotNull(backup);
        Assert.Equal(userJson.Replace("\r", ""), File.ReadAllText(backup).Replace("\r", ""));
        var root = JsonNode.Parse(File.ReadAllText(Settings));
        Assert.Equal("opus", root["model"]!.GetValue<string>());
        Assert.Equal("echo done", root["hooks"]!["Stop"]![0]!["hooks"]![0]!["command"]!.GetValue<string>());
        Assert.Equal("lint.cmd", root["hooks"]!["PostToolUse"]![0]!["hooks"]![0]!["command"]!.GetValue<string>());
        Assert.Equal(2, CountAynCommands(root));
    }

    [Fact]
    public void Install_twice_does_not_duplicate_entries()
    {
        ClaudeHookConfig.Install(ExePath);
        ClaudeHookConfig.Install(ExePath);

        var root = JsonNode.Parse(File.ReadAllText(Settings));
        Assert.Equal(2, CountAynCommands(root));
    }

    [Fact]
    public void Uninstall_removes_only_ayn_entries_and_keeps_user_hooks()
    {
        File.WriteAllText(Settings, """
        {
          "hooks": {
            "Stop": [ { "matcher": "", "hooks": [ { "type": "command", "command": "echo done" } ] } ]
          }
        }
        """);
        ClaudeHookConfig.Install(ExePath);

        var changed = ClaudeHookConfig.Uninstall();

        Assert.True(changed);
        Assert.False(ClaudeHookConfig.IsInstalled());
        var root = JsonNode.Parse(File.ReadAllText(Settings));
        Assert.Equal(0, CountAynCommands(root));
        Assert.Equal("echo done", root["hooks"]!["Stop"]![0]!["hooks"]![0]!["command"]!.GetValue<string>());
        Assert.Null(root["hooks"]!["PermissionRequest"]);
        Assert.Null(root["hooks"]!["Notification"]);
    }

    [Fact]
    public void Uninstall_when_nothing_installed_changes_nothing()
    {
        File.WriteAllText(Settings, "{ \"model\": \"opus\" }");

        Assert.False(ClaudeHookConfig.Uninstall());
        Assert.Equal("{ \"model\": \"opus\" }", File.ReadAllText(Settings));
    }

    [Fact]
    public void Invalid_json_throws_and_is_never_overwritten()
    {
        const string broken = "{ this is not json";
        File.WriteAllText(Settings, broken);

        Assert.ThrowsAny<Exception>(() => ClaudeHookConfig.Install(ExePath));
        Assert.Equal(broken, File.ReadAllText(Settings));
    }

    [Fact]
    public void Restore_latest_backup_brings_back_the_original_file()
    {
        const string original = "{ \"model\": \"opus\" }";
        File.WriteAllText(Settings, original);
        ClaudeHookConfig.Install(ExePath);

        var restored = ClaudeHookConfig.RestoreLatestBackup();

        Assert.NotNull(restored);
        Assert.Equal(original, File.ReadAllText(Settings));
    }
}
