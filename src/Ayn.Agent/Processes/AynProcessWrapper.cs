using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Ayn.Agent.Processes;

/// <summary>
/// The one place where Ayn starts a child program. Every child must pass these checks before it runs:
/// <list type="bullet">
/// <item>The executable is a <c>.exe</c> file that exists, is not a symbolic link or junction, and sits under one of
/// the allowed root folders after full path resolution, so <c>..</c> segments and sibling-prefix folders do not pass.</item>
/// <item>Arguments are passed as separate values (never through a shell) and contain no NUL or line breaks.</item>
/// <item>Secret-looking environment variables (tokens, keys, passwords) are removed from the child's environment.</item>
/// <item>Captured output is bounded, so a chatty child cannot grow the parent's memory without limit.</item>
/// <item>A child that runs past its timeout is killed together with its process tree.</item>
/// </list>
/// </summary>
public static class AynProcessWrapper
{
    public const int DefaultMaxOutputChars = 1 << 20;
    public const int MaxArgumentLength = 4096;

    private static readonly string[] SensitiveMarkers =
    {
        "TOKEN", "SECRET", "PASSWORD", "PASSWD", "APIKEY", "API_KEY", "PRIVATE_KEY", "CREDENTIAL", "COOKIE",
    };

    /// <summary>Resolves the executable and checks it against the allowed roots. Returns the full path.</summary>
    /// <exception cref="ProcessRejectedException">The executable is not allowed to run.</exception>
    public static string ValidateExecutable(string executable, IEnumerable<string>? allowedRoots)
    {
        if (string.IsNullOrWhiteSpace(executable) || executable.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0)
        {
            throw new ProcessRejectedException("The program name is empty or malformed.");
        }

        string full;
        try
        {
            full = Path.GetFullPath(executable.Trim('"'));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new ProcessRejectedException("The program path is not valid.");
        }

        if (!string.Equals(Path.GetExtension(full), ".exe", StringComparison.OrdinalIgnoreCase))
        {
            throw new ProcessRejectedException("Only .exe programs can be started.");
        }

        var roots = (allowedRoots ?? Array.Empty<string>())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => EnsureTrailingSeparator(Path.GetFullPath(r)))
            .ToList();
        if (roots.Count == 0)
        {
            throw new ProcessRejectedException("No folder is allowed to start programs.");
        }
        if (!roots.Any(root => full.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ProcessRejectedException("The program is outside the folders Ayn may start programs from.");
        }

        if (!File.Exists(full))
        {
            throw new ProcessRejectedException("The program does not exist.");
        }

        if ((File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0)
        {
            throw new ProcessRejectedException("Links and junctions cannot be started.");
        }

        return full;
    }

    /// <summary>
    /// Applies the checks to a prepared <see cref="ProcessStartInfo"/>: validates the executable and arguments,
    /// sets the full path, turns off the shell, and removes secret-looking environment variables.
    /// Used by long-running children, which keep their own process handling.
    /// </summary>
    public static void PrepareStartInfo(ProcessStartInfo startInfo, IEnumerable<string> allowedRoots)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        startInfo.FileName = ValidateExecutable(startInfo.FileName, allowedRoots);
        startInfo.UseShellExecute = false;
        startInfo.CreateNoWindow = true;
        ValidateArguments(startInfo.ArgumentList);
        RemoveSecretEnvironment(startInfo);
    }

    /// <summary>
    /// Runs a short-lived child to completion. Input goes to standard input, and standard output and error are
    /// captured up to <paramref name="maxOutputChars"/> each. A child still running after <paramref name="timeout"/>
    /// is killed with its process tree. Blocks the calling thread, so do not call it from a UI thread.
    /// </summary>
    /// <exception cref="ProcessRejectedException">The program or its arguments are not allowed.</exception>
    public static AynProcessResult Run(
        string executable,
        IEnumerable<string> allowedRoots,
        IReadOnlyList<string> arguments,
        string? input,
        TimeSpan timeout,
        int maxOutputChars = DefaultMaxOutputChars,
        string? workingDirectory = null)
    {
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        if (maxOutputChars < 0) throw new ArgumentOutOfRangeException(nameof(maxOutputChars));

        string full = ValidateExecutable(executable, allowedRoots);
        var startInfo = new ProcessStartInfo(full)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
            WorkingDirectory = workingDirectory ?? Path.GetDirectoryName(full)!,
        };
        foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);
        ValidateArguments(startInfo.ArgumentList);
        RemoveSecretEnvironment(startInfo);

        var stdout = new BoundedText(maxOutputChars);
        var stderr = new BoundedText(maxOutputChars);

        using var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) stdout.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderr.AppendLine(e.Data); };

        if (!process.Start())
        {
            throw new InvalidOperationException("The program could not be started.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            if (input is not null)
            {
                process.StandardInput.Write(input);
            }
            process.StandardInput.Close();
        }
        catch (System.IO.IOException)
        {
            // The program exited before reading its input. Its exit code explains why.
        }

        bool exited = process.WaitForExit((int)Math.Min(timeout.TotalMilliseconds, int.MaxValue));
        bool timedOut = false;
        if (!exited)
        {
            timedOut = true;
            KillTree(process);
        }

        // The parameterless wait makes sure the asynchronous output readers have drained.
        process.WaitForExit();

        return new AynProcessResult(
            timedOut ? null : process.ExitCode,
            stdout.Text,
            stderr.Text,
            timedOut,
            stdout.Truncated || stderr.Truncated);
    }

    /// <summary>Rejects arguments that are too long or contain characters that break command lines.</summary>
    public static void ValidateArguments(IEnumerable<string> arguments)
    {
        foreach (string argument in arguments)
        {
            if (argument is null || argument.Length > MaxArgumentLength)
            {
                throw new ProcessRejectedException("An argument is empty or too long.");
            }
            if (argument.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0)
            {
                throw new ProcessRejectedException("An argument contains a line break or a NUL character.");
            }
        }
    }

    /// <summary>True when an environment variable name looks like it holds a secret.</summary>
    public static bool IsSensitiveVariable(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string upper = name.ToUpperInvariant();
        return SensitiveMarkers.Any(marker => upper.Contains(marker, StringComparison.Ordinal));
    }

    private static void RemoveSecretEnvironment(ProcessStartInfo startInfo)
    {
        // Reading Environment copies the parent's variables into the start info, so they can be filtered here.
        var environment = startInfo.Environment;
        foreach (string key in environment.Keys.ToList())
        {
            if (IsSensitiveVariable(key)) environment.Remove(key);
        }
    }

    private static string EnsureTrailingSeparator(string path) =>
        path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar)
            ? path
            : path + Path.DirectorySeparatorChar;

    private static void KillTree(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // It exited on its own just now.
        }
    }

    /// <summary>Collects lines up to a character limit. Lines past the limit are read and dropped.</summary>
    private sealed class BoundedText
    {
        private readonly StringBuilder _builder = new();
        private readonly int _limit;
        private readonly object _gate = new();

        public BoundedText(int limit) => _limit = limit;

        public bool Truncated { get; private set; }

        public void AppendLine(string line)
        {
            lock (_gate)
            {
                if (_builder.Length >= _limit)
                {
                    Truncated = true;
                    return;
                }
                int room = _limit - _builder.Length;
                if (line.Length + 1 <= room)
                {
                    _builder.Append(line).Append('\n');
                }
                else
                {
                    _builder.Append(line, 0, room);
                    Truncated = true;
                }
            }
        }

        public string Text
        {
            get { lock (_gate) return _builder.ToString(); }
        }
    }
}

/// <summary>The result of a child program that ran to completion or was stopped.</summary>
public sealed record AynProcessResult(
    int? ExitCode,
    string Stdout,
    string Stderr,
    bool TimedOut,
    bool OutputTruncated)
{
    public bool Succeeded => !TimedOut && ExitCode == 0;
}

/// <summary>Raised when a child program is refused before it starts. The message is safe to show.</summary>
public sealed class ProcessRejectedException : InvalidOperationException
{
    public ProcessRejectedException(string message) : base(message)
    {
    }
}
