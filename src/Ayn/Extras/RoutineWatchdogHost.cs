using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ayn.Routine;
using WindowsBuddy.BuddyCapsule.Core;
using WindowsBuddy.Core;
using WindowsBuddy.Services.CoreAudio;
using WindowsBuddy.Services.Media;

namespace WindowsBuddy.Extras;

/// <summary>
/// WPF-side adapter for <see cref="RoutineWatchdogService"/>. Samples browser,
/// input and audio state every five seconds and publishes alerts through the
/// existing notch toast/priority dispatcher. No work is done on the UI thread.
/// </summary>
public sealed class RoutineWatchdogHost : IDisposable
{
    private static readonly string[] Browsers =
        { "chrome", "msedge", "brave", "firefox", "opera", "vivaldi" };

    private readonly PeriodicTimer _timer = new(TimeSpan.FromSeconds(5));
    private readonly RoutineWatchdogService _watchdog;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;
    private bool _disposed;

    public static RoutineWatchdogHost? Instance { get; private set; }

    public RoutineWatchdogSnapshot Snapshot => _watchdog.Snapshot;

    private RoutineWatchdogHost()
    {
        var config = new RoutineWatchdogConfig();
        config.Sanitize();
        _watchdog = new RoutineWatchdogService(config);
        _loop = Task.Run(LoopAsync);
    }

    public static void Start()
    {
        if (Instance is not null) return;
        Instance = new RoutineWatchdogHost();
    }

    private async Task LoopAsync()
    {
        try
        {
            while (await _timer.WaitForNextTickAsync(_cts.Token).ConfigureAwait(false))
            {
                var extras = AynExtrasService.Instance;
                var prayers = PrayerMoments(extras.Config.SalatEnabled, extras.TodayPrayers());
                var inputs = new WatchdogInputs(
                    DateTime.Now,
                    IsYouTubeActive(),
                    IsUserActive(),
                    prayers,
                    OnManualBreak: AynExtrasService.Instance.OnBreak);
                foreach (var alert in _watchdog.Tick(inputs)) Publish(alert);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            TransactionLogger.Warn("Routine watchdog stopped: " + ex.GetType().Name);
        }
    }

    /// <summary>The prayers the watchdog may alert about. Empty while prayer notifications are off.</summary>
    public static PrayerMoment[] PrayerMoments(bool enabled, IEnumerable<AynPrayerTime> prayers) =>
        AynSalatService.PrayersToRemind(enabled, prayers)
            .Select(p => new PrayerMoment(p.Name, p.Time, AynSalatService.IsJumuah(p.Name, p.Time)))
            .ToArray();

    private static void Publish(RoutineAlert alert)
    {
        // The countdown is re-emitted every tick for the whole break. Showing it would re-pop
        // the notch every 30 s, so only the initial stand-up alert is published.
        if (alert.Kind == RoutineAlertKind.StandUpCountdown) return;

        var priority = alert.Priority switch
        {
            >= RoutinePriority.Salat => AynNudgePriority.Salat,
            >= RoutinePriority.StandUp => AynNudgePriority.Break,
            >= RoutinePriority.Break => AynNudgePriority.Break,
            >= RoutinePriority.YouTube => AynNudgePriority.Ai,
            >= RoutinePriority.Meal => AynNudgePriority.Meal,
            _ => AynNudgePriority.Info
        };
        AynNudgeService.Instance.Show(alert.Key, alert.Title, alert.Message, priority, chime: ChimeFor(alert.Kind));

        if (alert.Kind is RoutineAlertKind.YouTubeWarning or RoutineAlertKind.StandUp)
            CapsuleWindow.Instance?.TriggerWatchdogEdgeLight();

        if (alert.Kind == RoutineAlertKind.PrayerAzan &&
            new RoutineWatchdogConfig().AutoPauseMediaOnAzan &&
            MediaService.Instance.IsPlaying)
        {
            MediaService.Instance.TogglePlayPause();
        }
    }

    /// <summary>Each routine alert gets its own sound. Null keeps the default chime for its notch type.</summary>
    private static WindowsBuddy.BuddyCapsule.Activity.AlertChime? ChimeFor(RoutineAlertKind kind) => kind switch
    {
        RoutineAlertKind.StandUp or RoutineAlertKind.GymPrep or RoutineAlertKind.GymGo => WindowsBuddy.BuddyCapsule.Activity.AlertChime.StandUp,
        RoutineAlertKind.Water => WindowsBuddy.BuddyCapsule.Activity.AlertChime.Water,
        RoutineAlertKind.Food => WindowsBuddy.BuddyCapsule.Activity.AlertChime.Meal,
        RoutineAlertKind.YouTubeWarning or RoutineAlertKind.YouTubeBreakPrompt or RoutineAlertKind.YouTubePersistent
            => WindowsBuddy.BuddyCapsule.Activity.AlertChime.YouTube,
        _ => null,
    };

    private static bool IsUserActive()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info)) return true;
        return unchecked(Environment.TickCount - (int)info.dwTime) < 3 * 60 * 1000;
    }

    private static bool IsYouTubeActive()
    {
        var foreground = GetForegroundWindow();
        var foregroundTitle = WindowTitle(foreground);
        var foregroundBrowser = IsBrowserProcess(foreground);
        if (foregroundBrowser && TitleMentionsYouTube(foregroundTitle)) return true;

        // Background tab with audio: a browser window mentioning YouTube plus
        // a non-trivial output peak (or active browser media session).
        var hasBrowserYouTubeWindow = false;
        EnumWindows((hwnd, _) =>
        {
            if (hwnd == foreground || !IsWindowVisible(hwnd)) return true;
            if (!IsBrowserProcess(hwnd)) return true;
            if (TitleMentionsYouTube(WindowTitle(hwnd))) hasBrowserYouTubeWindow = true;
            return !hasBrowserYouTubeWindow;
        }, IntPtr.Zero);

        if (!hasBrowserYouTubeWindow) return false;
        try
        {
            if (CoreAudioService.Instance.GetMasterPeakValue() > 0.001f) return true;
        }
        catch { }
        try
        {
            return MediaService.Instance.IsPlaying;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsBrowserProcess(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0) return false;
        try
        {
            using var process = Process.GetProcessById((int)pid);
            var name = process.ProcessName;
            return Browsers.Any(b => name.Equals(b, StringComparison.OrdinalIgnoreCase));
        }
        catch { return false; }
    }

    private static bool TitleMentionsYouTube(string title) =>
        !string.IsNullOrEmpty(title) && title.IndexOf("YouTube", StringComparison.OrdinalIgnoreCase) >= 0;

    private static string WindowTitle(IntPtr hwnd)
    {
        var length = GetWindowTextLength(hwnd);
        if (length <= 0) return string.Empty;
        var buffer = new StringBuilder(length + 1);
        GetWindowText(hwnd, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        _timer.Dispose();
        try { _loop.Wait(TimeSpan.FromSeconds(2)); } catch { }
        _cts.Dispose();
        Instance = null;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }
}
