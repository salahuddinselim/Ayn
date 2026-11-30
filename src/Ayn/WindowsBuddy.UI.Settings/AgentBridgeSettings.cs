using System;
using System.Windows;
using System.Windows.Controls;
using WindowsBuddy.Extras;
using WindowsBuddy.Extras.AgentBridge;

namespace WindowsBuddy.UI.Settings;

/// <summary>
/// Consent switch for the agent bridge, plus the undo path: the switch removes Ayn's hooks, and "Restore backup"
/// puts back the last Claude settings backup Ayn made.
/// </summary>
internal static class AgentBridgeSettings
{
    public static UIElement Build()
    {
        var cfg = AynExtrasService.Instance.Config;
        var status = SettingsTheme.Text(AgentBridgeManager.Describe(), 12.0, SettingsTheme.TextSecondary, FontWeights.Normal);

        var toggle = SUI.ToggleRow(
            "Show agent prompts in Ayn",
            "Claude Code can send permission requests to a small Ayn card, so you can Allow or Deny there. Off by default. Nothing is sent to any server.",
            cfg.AgentBridgeConsent,
            delegate(bool on)
            {
                try
                {
                    status.Text = on ? AgentBridgeManager.Enable() : Off();
                }
                catch (Exception ex)
                {
                    status.Text = "Could not change the setting: " + ex.Message;
                }
            },
            null,
            "setting-agent-bridge",
            () => cfg.AgentBridgeConsent);

        var restore = new SButton("Restore backup");
        restore.Click += delegate
        {
            try
            {
                var name = WindowsBuddy.Extras.AgentBridge.ClaudeHookConfig.RestoreLatestBackup();
                status.Text = name == null
                    ? "No backup found yet."
                    : "Restored " + name + ". This replaces the whole Claude settings file with that backup, so changes made after it are lost.";
            }
            catch (Exception ex)
            {
                status.Text = "Restore failed: " + ex.Message;
            }
        };

        return SUI.Group(
            toggle,
            SUI.Row("Undo", "Restores Claude's settings from the backup Ayn made before adding hooks.", restore),
            SUI.Row("Status", "", status));
    }

    private static string Off()
    {
        AgentBridgeManager.Disable();
        return "Off. Ayn's hooks were removed from Claude's settings. Your own hooks were left as they were.";
    }
}
