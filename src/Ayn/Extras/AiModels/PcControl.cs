using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WindowsBuddy.Core;
using WindowsBuddy.Tools.Notes;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>An app the user can open: a Store / packaged app (launched by AppUserModelId) or a Start menu shortcut.</summary>
public sealed record AppEntry(string Name, string Launch, bool IsStoreApp);

/// <summary>Finds an app by the name the user said. Pure logic, unit-tested.</summary>
public static class AppMatcher
{
    /// <summary>Letters and digits only, lower-cased: "WhatsApp Desktop" → "whatsappdesktop".</summary>
    public static string Key(string name)
    {
        return new string((name ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    }

    /// <summary>The best match, or null. An exact name beats a prefix, a prefix beats a word inside a name. Short queries never match inside a name.</summary>
    public static AppEntry Find(string query, IEnumerable<AppEntry> apps)
    {
        var q = Key(query);
        if (q.Length < 2) return null;

        AppEntry best = null;
        int bestScore = 0;
        foreach (var app in apps)
        {
            var k = Key(app.Name);
            if (k.Length == 0) continue;
            int score;
            if (k == q) score = 100;
            else if (k.StartsWith(q, StringComparison.Ordinal)) score = 80;
            else if (q.Length >= 4 && k.Contains(q, StringComparison.Ordinal)) score = 50;
            else if (k.Length >= 4 && q.Contains(k, StringComparison.Ordinal)) score = 40;
            else score = 0;

            if (score > bestScore || (score == bestScore && score > 0 && app.Name.Length < best.Name.Length))
            {
                best = app;
                bestScore = score;
            }
        }
        return bestScore > 0 ? best : null;
    }
}

/// <summary>
/// The real PC actions. Apps are found in the Start apps list (includes Store apps such as WhatsApp) and in the
/// Start menu shortcuts. Every failure is logged to the engine log and returned as a clear message.
/// </summary>
public sealed class WindowsPcActions : IPcActions
{
    public static readonly WindowsPcActions Instance = new();

    private static readonly TimeSpan IndexLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan StartAppsTimeout = TimeSpan.FromSeconds(10);
    private readonly SemaphoreSlim _indexGate = new(1, 1);
    private List<AppEntry> _index;
    private DateTime _indexedUtc = DateTime.MinValue;

    public async Task<PcActionResult> OpenAppAsync(string name, CancellationToken ct)
    {
        var query = (name ?? "").Trim();
        if (query.Length == 0) return Fail("Say the name of the app to open.");

        var apps = await IndexAsync(ct).ConfigureAwait(false);
        var match = AppMatcher.Find(query, apps);
        if (match is null)
        {
            TransactionLogger.Warn("PC open: no installed app matches " + query + " (searched " + apps.Count + " apps and shortcuts).");
            return Fail("I couldn't find an app called \"" + query + "\" on this PC. Use the name shown in the Start menu.");
        }

        try
        {
            var info = match.IsStoreApp
                ? new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + match.Launch) { UseShellExecute = true }
                : new ProcessStartInfo(match.Launch) { UseShellExecute = true };
            Process.Start(info);
            TransactionLogger.Info("PC open: opened " + match.Name + " for request " + query + ".");
            return new PcActionResult(true, "Opening " + match.Name + ".");
        }
        catch (Win32Exception ex)
        {
            TransactionLogger.Warn("PC control: Windows blocked or could not open \"" + match.Name + "\": " + ex.Message + " (code " + ex.NativeErrorCode + ").");
            return Fail("Windows would not open " + match.Name + ". " + ex.Message);
        }
        catch (Exception ex)
        {
            TransactionLogger.Error("PC control: opening \"" + match.Name + "\" failed", ex);
            return Fail("I couldn't open " + match.Name + ". Details are in the Ayn log.");
        }
    }

    /// <summary>
    /// Asks each matching app window to close, the same as its close button, so unsaved work can still prompt. Nothing is
    /// force-killed. Every window of the app is asked (a browser can have several), and the reply says what closed and what
    /// is still open. The log shows what was running and which process matched, with names but never window titles.
    /// </summary>
    public async Task<PcActionResult> CloseAppAsync(string name, CancellationToken ct)
    {
        var running = new List<RunningApp>();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                running.Add(new RunningApp(p.Id, p.ProcessName, p.MainWindowHandle != IntPtr.Zero));
            }
            catch (Exception)
            {
                // The process ended while it was listed, or access was denied. It is skipped.
            }
            finally
            {
                p.Dispose();
            }
        }

        var plan = CloseAppPlanner.Plan(name, running);
        TransactionLogger.Info(CloseAppPlanner.Describe(name, running, plan));
        switch (plan.Outcome)
        {
            case CloseOutcome.NotRunning:
                return Fail(plan.Message);
            case CloseOutcome.Protected:
                TransactionLogger.Warn("PC close: refused, " + plan.App.ProcessName + " is a protected Windows or Ayn process.");
                return Fail(plan.Message);
            case CloseOutcome.NoWindow:
                return Fail(plan.Message);
        }

        int closed = 0;
        var stillOpen = new List<string>();
        foreach (var target in plan.Targets)
        {
            try
            {
                using var process = Process.GetProcessById(target.Pid);
                if (!process.CloseMainWindow())
                {
                    TransactionLogger.Warn("PC close: Windows did not accept the close request for " + target.ProcessName + " pid " + target.Pid + ".");
                    stillOpen.Add(target.ProcessName);
                    continue;
                }
                if (await WaitForExitAsync(process, TimeSpan.FromSeconds(4), ct).ConfigureAwait(false))
                {
                    closed++;
                    TransactionLogger.Info("PC close: " + target.ProcessName + " pid " + target.Pid + " closed.");
                }
                else
                {
                    TransactionLogger.Info("PC close: " + target.ProcessName + " pid " + target.Pid + " is still open after 4 s; it may be asking to save.");
                    stillOpen.Add(target.ProcessName);
                }
            }
            catch (ArgumentException)
            {
                // Already gone: that counts as closed.
                closed++;
            }
            catch (Exception ex)
            {
                TransactionLogger.Warn("PC close: closing " + target.ProcessName + " pid " + target.Pid + " failed: " + ex.Message);
                stillOpen.Add(target.ProcessName);
            }
        }

        var app = plan.Targets[0].ProcessName;
        int total = plan.Targets.Count;
        if (stillOpen.Count == 0)
        {
            TransactionLogger.Info("PC close: " + app + ", closed " + closed + " of " + total + " windows.");
            return new PcActionResult(true, total == 1 ? "Closed " + app + "." : "Closed " + app + " (" + total + " windows).");
        }
        TransactionLogger.Info("PC close: " + app + ", closed " + closed + " of " + total + " windows; still open: " + string.Join(", ", stillOpen) + ".");
        return new PcActionResult(true, "Closed " + closed + " of " + total + " windows of " + app + ". " + app + " is still open. It may be asking you to save first.");
    }

    private static async Task<bool> WaitForExitAsync(Process process, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (process.HasExited) return true;
            ct.ThrowIfCancellationRequested();
            await Task.Delay(200, ct).ConfigureAwait(false);
            process.Refresh();
        }
        return process.HasExited;
    }

    public PcActionResult LockPc() => Run("rundll32.exe", "user32.dll,LockWorkStation", "lock the PC");

    public PcActionResult OpenSettings() => Run("ms-settings:", null, "open Settings");

    public PcActionResult OpenTaskManager() => Run("taskmgr.exe", null, "open Task Manager");

    private static PcActionResult Run(string file, string args, string what)
    {
        try
        {
            Process.Start(args is null ? new ProcessStartInfo(file) { UseShellExecute = true } : new ProcessStartInfo(file, args) { UseShellExecute = true });
            TransactionLogger.Info("PC control: " + what + ".");
            return new PcActionResult(true, "Done.");
        }
        catch (Exception ex)
        {
            TransactionLogger.Warn("PC control: could not " + what + ": " + ex.Message);
            return Fail("I couldn't " + what + ". " + ex.Message);
        }
    }

    private static PcActionResult Fail(string message) => new(false, message);

    /// <summary>The app list, refreshed every ten minutes. Store apps come from Get-StartApps; shortcuts from the Start menu folders.</summary>
    private async Task<List<AppEntry>> IndexAsync(CancellationToken ct)
    {
        await _indexGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_index is not null && DateTime.UtcNow - _indexedUtc < IndexLifetime) return _index;
            var apps = new List<AppEntry>();
            apps.AddRange(await StartAppsAsync(ct).ConfigureAwait(false));
            apps.AddRange(ShortcutApps());
            _index = apps;
            _indexedUtc = DateTime.UtcNow;
            return apps;
        }
        finally
        {
            _indexGate.Release();
        }
    }

    internal static IEnumerable<AppEntry> ShortcutApps()
    {
        var folders = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        };
        foreach (var folder in folders.Where(f => !string.IsNullOrEmpty(f) && Directory.Exists(f)))
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(folder, "*.lnk", SearchOption.AllDirectories);
            }
            catch (Exception ex)
            {
                TransactionLogger.Warn("PC control: could not list Start menu folder " + folder + ": " + ex.Message);
                continue;
            }
            foreach (var file in files)
            {
                var name = Path.GetFileNameWithoutExtension(file);
                if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)) continue;
                yield return new AppEntry(name, file, IsStoreApp: false);
            }
        }
    }

    private static async Task<List<AppEntry>> StartAppsAsync(CancellationToken ct)
    {
        var result = new List<AppEntry>();
        try
        {
            var psi = new ProcessStartInfo("powershell.exe",
                "-NoProfile -NonInteractive -Command \"Get-StartApps | ForEach-Object { $_.Name + '|' + $_.AppID }\"")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var process = Process.Start(psi);
            if (process is null)
            {
                TransactionLogger.Warn("PC control: PowerShell did not start, so Store apps are not listed.");
                return result;
            }
            var readTask = process.StandardOutput.ReadToEndAsync();
            var exited = await Task.Run(() => process.WaitForExit((int)StartAppsTimeout.TotalMilliseconds), ct).ConfigureAwait(false);
            if (!exited)
            {
                try { process.Kill(); } catch (InvalidOperationException) { }
                TransactionLogger.Warn("PC control: listing Store apps timed out; only Start menu shortcuts are searched.");
                return result;
            }
            var output = await readTask.ConfigureAwait(false);
            foreach (var line in output.Split('\n'))
            {
                var parts = line.Trim().Split('|', 2);
                if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0) continue;
                result.Add(new AppEntry(parts[0], parts[1], IsStoreApp: true));
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            TransactionLogger.Warn("PC control: listing Store apps failed: " + ex.Message);
        }
        return result;
    }
}

/// <summary>Writes a note through the Notes store and reports success only once the note is durable on disk.</summary>
public sealed class NotesNoteWriter : INoteWriter
{
    public static readonly NotesNoteWriter Instance = new();

    public PcActionResult Create(string body)
    {
        try
        {
            var service = NotesService.Instance;
            service.CreateNote(null, body);
            service.Flush();
            return new PcActionResult(true, "saved");
        }
        catch (Exception ex)
        {
            TransactionLogger.Error("Notes: note creation failed", ex);
            return new PcActionResult(false, "The notes store did not save it (" + ex.Message + ").");
        }
    }
}
