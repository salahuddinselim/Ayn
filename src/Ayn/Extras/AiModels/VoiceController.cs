using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using WindowsBuddy.BuddyCapsule.Core;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Core;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// Starts a voice question from the notch header button or the global Alt+V hotkey. Each press records for
/// six seconds, then shows the answer as a notch toast. A press while listening is ignored.
/// (Hold-to-talk needs a key-release hook and is not in this version.)
/// </summary>
public static class VoiceController
{
    private const int HotkeyId = 0xA511;
    private const uint ModAlt = 0x0001;
    private const uint VkV = 0x56;
    private const int WmHotkey = 0x0312;
    private static readonly IntPtr HwndMessage = new(-3);

    private static HwndSource _source;
    private static bool _listening;

    public static event Action<bool> ListeningChanged;

    public static bool IsListening => _listening;

    /// <summary>Registers Alt+V on a hidden message-only window. Call once, on the UI thread.</summary>
    public static void Start()
    {
        if (_source != null) return;
        _source = new HwndSource(new HwndSourceParameters("AynVoiceHotkey") { ParentWindow = HwndMessage });
        _source.AddHook(WndProc);
        bool ok = RegisterHotKey(_source.Handle, HotkeyId, ModAlt, VkV);
        TransactionLogger.Info(ok ? "Voice hotkey Alt+V registered." : "Voice hotkey Alt+V is already used by another app.");
    }

    public static void Stop()
    {
        if (_source == null) return;
        UnregisterHotKey(_source.Handle, HotkeyId);
        _source.Dispose();
        _source = null;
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
        }
        catch (Exception ex)
        {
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
