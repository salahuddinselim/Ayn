using System;
using System.Linq;

namespace WindowsBuddy.Tools.Drop;

/// <summary>
/// What the Drop panel says about the PIN. The PIN is shown on the QR screen and kept on the connected and transfer
/// screens, so the user can still read it after the phone scans the code. Pure text, so it is unit-tested directly.
/// </summary>
public static class DropPinDisplay
{
    /// <summary>The reminder under the PIN. The phone needs the PIN again if the page is reloaded.</summary>
    public const string Reminder = "Remember this PIN. Your phone needs it to send files to this PC.";

    /// <summary>True when a PIN is set and the panel should show it.</summary>
    public static bool ShouldShow(string pin) => !string.IsNullOrEmpty(pin);

    /// <summary>The digits with spaces between them, for example "4821" becomes "4 8 2 1", so each one reads clearly.</summary>
    public static string Spaced(string pin) =>
        string.Join(" ", (pin ?? "").Where(char.IsDigit).Select(c => c.ToString()));
}
