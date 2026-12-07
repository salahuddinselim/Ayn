using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace WindowsBuddy.Services;

/// <summary>
/// Rules for opening files that came from another device (Drop) or from an imported backup. Program and script
/// types are shown in Explorer instead of being run by a single click.
/// </summary>
public static class UntrustedFiles
{
    private static readonly HashSet<string> RunnableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".com", ".scr", ".pif", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse",
        ".wsf", ".wsh", ".hta", ".lnk", ".url", ".scf", ".msi", ".msp", ".msc", ".cpl", ".reg", ".jar",
        ".appref-ms", ".application", ".library-ms", ".searchconnector-ms", ".settingcontent-ms", ".chm",
        ".dll", ".inf", ".gadget", ".diagcab", ".xll", ".appx", ".msix", ".appinstaller",
    };

    /// <summary>True when opening the file runs code (programs, scripts, shortcuts, installers).</summary>
    public static bool IsRunnable(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        // Windows ignores trailing dots and spaces, so "x.exe." runs as "x.exe".
        string trimmed = path.TrimEnd(' ', '.');
        return RunnableExtensions.Contains(Path.GetExtension(trimmed));
    }

    /// <summary>True when the file carries a Mark-of-the-Web from the internet or an untrusted zone (ZoneId 3 or 4).</summary>
    public static bool HasInternetZone(string path)
    {
        try
        {
            string zone = File.ReadAllText(path + ":Zone.Identifier");
            return zone.Contains("ZoneId=3", StringComparison.OrdinalIgnoreCase)
                || zone.Contains("ZoneId=4", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Selects the file in Explorer without running it.</summary>
    public static void Reveal(string path)
    {
        Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
    }
}
