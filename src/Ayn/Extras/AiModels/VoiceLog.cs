using System;
using System.IO;
using WindowsBuddy.Services;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// Voice and model-download log at AppPaths.DataDir\logs\voice.log. Errors are written with the full
/// exception text (inner exceptions included). Logging never throws.
/// </summary>
public static class VoiceLog
{
    private static readonly object Gate = new();

    public static string FilePath => Path.Combine(AppPaths.DataDir, "logs", "voice.log");

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception ex = null) =>
        Write("ERROR", ex == null ? message : message + Environment.NewLine + ex);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.AppendAllText(FilePath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // A logging failure must not break voice.
        }
    }
}
