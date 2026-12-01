using System;
using System.Runtime.InteropServices;

namespace WindowsBuddy.Services.Media;

/// <summary>
/// Pure routing rules for media commands, kept free of Windows calls so they can be unit tested.
/// </summary>
public static class MediaKeyRouting
{
    public const byte VK_MEDIA_NEXT_TRACK = 0xB0;
    public const byte VK_MEDIA_PREV_TRACK = 0xB1;
    public const byte VK_MEDIA_PLAY_PAUSE = 0xB3;

    /// <summary>The virtual media key for a command, or null when the command has no key (seek).</summary>
    public static byte? VirtualKeyFor(string method) => method switch
    {
        "TrySkipNextAsync" => VK_MEDIA_NEXT_TRACK,
        "TrySkipPreviousAsync" => VK_MEDIA_PREV_TRACK,
        "toggle" => VK_MEDIA_PLAY_PAUSE,
        _ => null,
    };

    /// <summary>
    /// Fall back to the hardware media key when the session API could not do the job: no session,
    /// the session does not advertise the action, or the call returned false / timed out.
    /// Seeks never fall back, because a media key cannot seek.
    /// </summary>
    public static bool ShouldFallBack(string method, bool sessionFound, bool supported, bool accepted, bool isSeek)
    {
        if (isSeek || VirtualKeyFor(method) == null) return false;
        return !sessionFound || !supported || !accepted;
    }
}

/// <summary>Sends a Windows virtual media key to whatever app currently owns media keys.</summary>
public static class MediaKeys
{
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    /// <summary>Presses and releases the media key for <paramref name="method"/>. Returns false if nothing was sent.</summary>
    public static bool Send(string method)
    {
        byte? vk = MediaKeyRouting.VirtualKeyFor(method);
        if (vk == null) return false;
        var down = new INPUT { type = INPUT_KEYBOARD };
        down.u.ki = new KEYBDINPUT { wVk = vk.Value };
        var up = new INPUT { type = INPUT_KEYBOARD };
        up.u.ki = new KEYBDINPUT { wVk = vk.Value, dwFlags = KEYEVENTF_KEYUP };
        uint sent = SendInput(2, new[] { down, up }, Marshal.SizeOf(typeof(INPUT)));
        return sent == 2;
    }
}

/// <summary>
/// Keeps the notch from reacting to brief play/pause flicker: a change in playing state only counts after
/// it has held for <see cref="Hold"/>. Pure logic, so it can be tested directly.
/// </summary>
public static class PlaybackSettle
{
    public static readonly TimeSpan Hold = TimeSpan.FromSeconds(2.5);

    public static bool Apply(bool current, bool raw, ref bool? candidate, ref DateTime? since, DateTime now)
    {
        if (raw == current)
        {
            candidate = null;
            since = null;
            return current;
        }
        if (candidate != raw || since == null)
        {
            candidate = raw;
            since = now;
        }
        if (now - since.Value >= Hold)
        {
            candidate = null;
            since = null;
            return raw;
        }
        return current;
    }
}
