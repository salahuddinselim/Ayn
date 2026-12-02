using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using WindowsBuddy.BuddyCapsule.Core;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Core;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// Starts a voice question from the notch header button or the global hotkey. Each press records for
/// six seconds, then shows the answer as a notch toast. A press while listening is ignored.
/// The hotkey is Alt+V, or Ctrl+Shift+Space if another app already uses Alt+V.
/// (Hold-to-talk needs a key-release hook and is not in this version.)
/// </summary>
public static class VoiceController
{
    private const int HotkeyId = 0xA511;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint VkV = 0x56;
    private const uint VkSpace = 0x20;
    private const int WmHotkey = 0x0312;
    private static readonly IntPtr HwndMessage = new(-3);

    private static HwndSource _source;
    private static bool _listening;
    private static readonly Dictionary<string, int> LastProgressStep = new();
    private static readonly object ProgressGate = new();

    public static event Action<bool> ListeningChanged;

    public static bool IsListening => _listening;

    /// <summary>The shortcut that is active now ("Alt+V" or "Ctrl+Shift+Space"), or null if none could be registered.</summary>
    public static string ActiveShortcut { get; private set; }

    /// <summary>Registers the voice hotkey on a hidden message-only window. Call once, on the UI thread.</summary>
    public static void Start()
    {
        if (_source != null) return;
        _source = new HwndSource(new HwndSourceParameters("AynVoiceHotkey") { ParentWindow = HwndMessage });
        _source.AddHook(WndProc);

        ModelDownloads.Started += OnDownloadStarted;
        ModelDownloads.Progress += OnDownloadProgress;
        ModelDownloads.Failed += OnDownloadFailed;

        if (RegisterHotKey(_source.Handle, HotkeyId, ModAlt, VkV))
        {
            ActiveShortcut = "Alt+V";
            TransactionLogger.Info("Voice hotkey Alt+V registered.");
        }
        else
        {
            VoiceLog.Warn("Alt+V is already used by another app. Trying Ctrl+Shift+Space.");
            if (RegisterHotKey(_source.Handle, HotkeyId, ModControl | ModShift, VkSpace))
            {
                ActiveShortcut = "Ctrl+Shift+Space";
                TransactionLogger.Info("Voice hotkey Alt+V is taken; Ctrl+Shift+Space registered instead.");
            }
            else
            {
                ActiveShortcut = null;
                VoiceLog.Warn("Neither Alt+V nor Ctrl+Shift+Space could be registered. Use the notch mic button.");
                TransactionLogger.Warn("Voice hotkey unavailable: Alt+V and Ctrl+Shift+Space are both taken.");
            }
        }
    }

    public static void Stop()
    {
        if (_source == null) return;
        UnregisterHotKey(_source.Handle, HotkeyId);
        _source.Dispose();
        _source = null;
        ActiveShortcut = null;
        ModelDownloads.Started -= OnDownloadStarted;
        ModelDownloads.Progress -= OnDownloadProgress;
        ModelDownloads.Failed -= OnDownloadFailed;
    }

    /// <summary>Same as the hotkey: start one listen-and-answer cycle.</summary>
    public static void Listen()
    {
        if (_listening) return;
        _ = RunAsync();
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            Listen();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private static async System.Threading.Tasks.Task RunAsync()
    {
        SetListening(true);
        try
        {
            var (heard, reply) = await VoiceAssistant.Instance.ListenAndAnswerAsync(6);
            Show("You: " + heard, reply);
            VoiceSpeaker.Speak(reply);
        }
        catch (Exception ex)
        {
            VoiceLog.Error("Voice request failed", ex);
            Show("Voice", ex.Message);
        }
        finally
        {
            SetListening(false);
        }
    }

    private static void SetListening(bool on)
    {
        _listening = on;
        var app = Application.Current;
        if (app == null) return;
        app.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
        {
            ListeningChanged?.Invoke(on);
            if (on) NotchStatus.Pulse(ThemeTokens.Accent.Color);
        }));
    }

    private static void OnDownloadStarted(LocalModel model)
    {
        Show("Voice", "Downloading " + DescribeModel(model) + "…");
    }

    /// <summary>Shows progress in the notch at 25% steps, and once more when the file is ready.</summary>
    private static void OnDownloadProgress(LocalModel model, double fraction)
    {
        int step = (int)Math.Floor(fraction * 4);
        lock (ProgressGate)
        {
            if (LastProgressStep.TryGetValue(model.Id, out var last) && last == step && fraction < 1) return;
            LastProgressStep[model.Id] = step;
        }
        if (fraction >= 1)
        {
            lock (ProgressGate) LastProgressStep.Remove(model.Id);
            Show("Voice", DescribeModel(model) + " is ready.");
        }
        else if (step > 0)
        {
            Show("Voice", "Downloading " + DescribeModel(model) + "… " + (step * 25) + "%");
        }
    }

    private static void OnDownloadFailed(LocalModel model, Exception ex)
    {
        lock (ProgressGate) LastProgressStep.Remove(model.Id);
        Show("Voice", "Download failed: " + ex.Message + " (details in voice.log)");
    }

    private static string DescribeModel(LocalModel model) =>
        model.Name + " (" + (model.ExpectedBytes / 1048576) + " MB)";

    private static void Show(string title, string message)
    {
        var app = Application.Current;
        if (app == null) return;
        var text = message.Length > 220 ? message.Substring(0, 220) + "…" : message;
        app.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() => CapsuleWindow.ShowToast(title, text)));
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
