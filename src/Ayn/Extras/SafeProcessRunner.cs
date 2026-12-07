using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace WindowsBuddy.Extras;

public static class SafeProcessRunner
{
    private const int MaxCapturedChars = 1_048_576;

    private static readonly string[] AllowedExecutables =
        { "soffice", "soffice.exe", "powershell", "powershell.exe", "netsh", "netsh.exe" };

    public static bool Run(ProcessStartInfo startInfo, int timeoutMs, out string stdout, out string stderr)
    {
        var outBuilder = new StringBuilder();
        var errBuilder = new StringBuilder();

        if (!IsAllowed(startInfo))
        {
            stdout = string.Empty;
            stderr = "Executable rejected by allow-list.";
            return false;
        }

        startInfo.UseShellExecute = false;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;

        using var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (outBuilder)
                if (outBuilder.Length < MaxCapturedChars) outBuilder.AppendLine(e.Data);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (errBuilder)
                if (errBuilder.Length < MaxCapturedChars) errBuilder.AppendLine(e.Data);
        };

        if (!process.Start())
        {
            stdout = string.Empty;
            stderr = "Process did not start.";
            return false;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        var exited = process.WaitForExit(timeoutMs);
        if (exited)
        {
            process.WaitForExit();
        }
        else
        {
            try { process.Kill(true); } catch { }
            try { process.WaitForExit(2000); } catch { }
        }

        lock (outBuilder) stdout = outBuilder.ToString();
        lock (errBuilder) stderr = errBuilder.ToString();
        return exited && process.ExitCode == 0;
    }

    private static string ResolveExecutable(string requested, string name)
    {
        var stem = Path.GetFileNameWithoutExtension(name);
        if (stem.Equals("powershell", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        if (stem.Equals("netsh", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(Environment.SystemDirectory, "netsh.exe");
        return Path.IsPathFullyQualified(requested) && File.Exists(requested) ? requested : null;
    }

    private static bool IsAllowed(ProcessStartInfo startInfo)
    {
        if (startInfo is null || string.IsNullOrWhiteSpace(startInfo.FileName)) return false;
        if (startInfo.Arguments.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0) return false;

        var requested = startInfo.FileName.Trim('"');
        var name = Path.GetFileName(requested);
        if (!AllowedExecutables.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase))) return false;

        // A bare name is resolved through the current folder and PATH, where a planted copy could run instead.
        // Windows tools always run from System32; other programs need a full path to a file that exists.
        var resolved = ResolveExecutable(requested, name);
        if (resolved is null) return false;
        startInfo.FileName = resolved;

        foreach (var argument in startInfo.ArgumentList)
        {
            if (string.IsNullOrWhiteSpace(argument) || argument.Length > 4096) return false;
            if (argument.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0) return false;
        }
        return true;
    }
}
