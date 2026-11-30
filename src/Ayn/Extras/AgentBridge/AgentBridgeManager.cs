using System;
using System.Windows;
using System.Windows.Threading;
using WindowsBuddy.BuddyCapsule.Core;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Services;

namespace WindowsBuddy.Extras.AgentBridge;

/// <summary>
/// Owns the consent switch: turning it on installs the Claude hooks and starts the local bridge; turning it off
/// removes Ayn's hooks and stops the bridge. Nothing is installed without the user's explicit switch.
/// </summary>
public static class AgentBridgeManager
{
    static AgentBridgeManager()
    {
        AgentBridgeServer.Instance.RequestReceived += request => Dispatch(() =>
        {
            ApprovalCard.Show(request);
            NotchStatus.Pulse(ThemeTokens.Accent.Color);
        });
        AgentBridgeServer.Instance.NoticeReceived += notice => Dispatch(() =>
        {
            CapsuleWindow.ShowToast(notice.Agent, notice.Message);
            NotchStatus.Pulse(ThemeTokens.Accent.Color);
        });
    }

    /// <summary>Turns the bridge on. Returns a status line for the settings page.</summary>
    public static string Enable()
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Ayn's program path is unknown.");
        AgentBridgeServer.EnsureToken();
        var backup = ClaudeHookConfig.Install(exe);
        AgentBridgeServer.Instance.Start();

        var cfg = AynExtrasService.Instance.Config;
        cfg.AgentBridgeConsent = true;
        cfg.Save();
        PermissionStore.Update(p => p.AgentBridge = true);
        return backup == null
            ? "On. Claude's settings file was created with Ayn's hooks. No earlier file existed, so there is no backup."
            : "On. Claude's settings were backed up to " + System.IO.Path.GetFileName(backup) + " before Ayn's hooks were added.";
    }

    /// <summary>Turns the bridge off and removes Ayn's hooks. The user's own hooks are left alone.</summary>
    public static void Disable()
    {
        ClaudeHookConfig.Uninstall();
        AgentBridgeServer.Instance.Stop();
        var cfg = AynExtrasService.Instance.Config;
        cfg.AgentBridgeConsent = false;
        cfg.Save();
        PermissionStore.Update(p => p.AgentBridge = false);
    }

    /// <summary>Starts the bridge at app launch, only if the user turned it on earlier.</summary>
    public static void StartIfConsented()
    {
        // Gate: the bridge runs only if the permission flag is on. Older installs stored consent in the config,
        // so that value is copied into the permission file once.
        var cfg = AynExtrasService.Instance.Config;
        if (cfg.AgentBridgeConsent && !PermissionStore.Current.AgentBridge)
        {
            PermissionStore.Update(p => p.AgentBridge = true);
        }
        if (!PermissionStore.Current.AgentBridge) return;
        AgentBridgeServer.Instance.Start();
    }

    public static string Describe()
    {
        var cfg = AynExtrasService.Instance.Config;
        if (!cfg.AgentBridgeConsent) return "Off. Ayn does not change Claude's settings.";
        return ClaudeHookConfig.IsInstalled()
            ? "On. Ayn's hooks are installed in Claude's settings."
            : "On, but Claude's settings no longer contain Ayn's hooks. Turn it off and on to repair.";
    }

    private static void Dispatch(Action action)
    {
        var app = Application.Current;
        if (app == null) return;
        app.Dispatcher.BeginInvoke(DispatcherPriority.Normal, action);
    }
}
