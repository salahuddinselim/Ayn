using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ayn.Agent.Processes;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// Runs the espeak-ng command-line program (GPL-3.0, shipped as a separate program in Assets\espeak-ng) for
/// Bengali phonemes. It is a short-lived child process: text goes in on stdin, phonemes come out on stdout.
/// Ayn never links espeak-ng as a library. Every start goes through <see cref="AynProcessWrapper"/>, so the program
/// must sit in its own folder, output is bounded, and a child that hangs is killed after the timeout.
/// </summary>
public static class EspeakNgRunner
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Phonemes for one piece of text in the given espeak voice (for example "bn" or "en-us").</summary>
    /// <param name="allowedRoot">The folder the program must live in (the espeak-ng folder shipped with Ayn).</param>
    public static string Phonemize(string exePath, string allowedRoot, string dataFolder, string voice, string piece, TimeSpan? timeout = null)
    {
        var args = new List<string>
        {
            "--path=" + dataFolder,
            "-q", "--ipa", "--sep=_", "-v", voice, "--stdin",
        };
        return RunProcess(exePath, allowedRoot, args, piece.TrimEnd('\n') + "\n", timeout ?? DefaultTimeout);
    }

    /// <summary>
    /// Runs the program through <see cref="AynProcessWrapper"/>, writes the input, and returns its standard output.
    /// The program must be inside <paramref name="allowedRoot"/>.
    /// Throws <see cref="TimeoutException"/> when it runs longer than the timeout (the process tree is killed),
    /// and <see cref="InvalidOperationException"/> when it is refused or exits with an error.
    /// </summary>
    public static string RunProcess(string fileName, string allowedRoot, IEnumerable<string> arguments, string input, TimeSpan timeout)
    {
        AynProcessResult result = AynProcessWrapper.Run(
            fileName,
            new[] { allowedRoot },
            arguments.ToList(),
            input,
            timeout);

        if (result.TimedOut)
        {
            throw new TimeoutException("The phoneme program did not finish within " + (int)timeout.TotalSeconds + " seconds.");
        }
        if (result.ExitCode != 0)
        {
            string detail = result.Stderr.Trim();
            throw new InvalidOperationException("The phoneme program failed with exit code " + result.ExitCode
                + (detail.Length > 0 ? ": " + detail : "."));
        }
        return result.Stdout;
    }
}
