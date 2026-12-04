using System;
using System.Collections.Generic;
using System.Linq;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>A process that is running. HasWindow is true when it has a visible main window the user can close.</summary>
public sealed record RunningApp(int Pid, string ProcessName, bool HasWindow);

public enum CloseOutcome
{
    NotRunning,
    Protected,
    NoWindow,
    Close,
}

/// <summary>
/// What closing an app will do. For Close, <see cref="Targets"/> lists every process with a window that matches, since
/// a browser or Office app can have several windows (processes) open at once.
/// </summary>
public sealed record CloseAppPlan(CloseOutcome Outcome, RunningApp App, string Message)
{
    public IReadOnlyList<RunningApp> Targets { get; init; } = Array.Empty<RunningApp>();
}

/// <summary>
/// Picks the running processes a "close &lt;app&gt;" request means. Pure logic, unit-tested.
/// The name is matched against process names, with aliases for the names people say ("microsoft edge" is msedge,
/// "task manager" is taskmgr). Windows shell and system processes and Ayn itself are never chosen, so a mistyped
/// name cannot shut down Windows or this app.
/// </summary>
public static class CloseAppPlanner
{
    private static readonly HashSet<string> ProtectedProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "ayn", "csrss", "winlogon", "services", "lsass", "svchost", "dwm", "system", "idle",
        "sihost", "taskhostw", "fontdrvhost", "shellexperiencehost", "startmenuexperiencehost", "searchhost",
        "applicationframehost", "runtimebroker",
    };

    /// <summary>What people say, as the key of the name (letters and digits only), and the process names it means.</summary>
    private static readonly Dictionary<string, string[]> Aliases = new(StringComparer.Ordinal)
    {
        ["microsoftedge"] = new[] { "msedge" },
        ["edge"] = new[] { "msedge" },
        ["googlechrome"] = new[] { "chrome" },
        ["bravebrowser"] = new[] { "brave" },
        ["vscode"] = new[] { "code" },
        ["visualstudiocode"] = new[] { "code" },
        ["microsoftword"] = new[] { "winword" },
        ["word"] = new[] { "winword" },
        ["microsoftexcel"] = new[] { "excel" },
        ["microsoftpowerpoint"] = new[] { "powerpnt" },
        ["powerpoint"] = new[] { "powerpnt" },
        ["taskmanager"] = new[] { "taskmgr" },
        ["microsoftteams"] = new[] { "ms-teams", "teams" },
        ["teams"] = new[] { "ms-teams" },
        ["paint"] = new[] { "mspaint" },
        ["calculator"] = new[] { "calculatorapp", "calc" },
        ["outlook"] = new[] { "olk", "outlook" },
        ["terminal"] = new[] { "windowsterminal" },
        ["whatsapp"] = new[] { "whatsapp", "whatsapproot" },
    };

    /// <summary>The names a query can mean: the query itself and any alias for it.</summary>
    public static IReadOnlyList<string> NamesFor(string query)
    {
        var key = AppMatcher.Key(query);
        var names = new List<string> { key };
        if (Aliases.TryGetValue(key, out var mapped)) names.AddRange(mapped);
        return names;
    }

    /// <summary>
    /// True when a running process is the app the query names. Closing needs an exact name (or alias), not a partial
    /// one: "edge" must not close msedgewebview2, which other apps use for their windows.
    /// </summary>
    public static bool Matches(string query, RunningApp process)
    {
        if (AppMatcher.Key(query).Length < 2) return false;
        var processKey = AppMatcher.Key(process.ProcessName);
        return NamesFor(query).Any(name => name == processKey);
    }

    public static CloseAppPlan Plan(string query, IEnumerable<RunningApp> running)
    {
        var name = (query ?? "").Trim();
        if (name.Length == 0) return new CloseAppPlan(CloseOutcome.NotRunning, null, "Say the name of the app to close.");

        var processes = (running ?? Array.Empty<RunningApp>()).Where(p => !string.IsNullOrEmpty(p.ProcessName)).ToList();
        var matches = processes.Where(p => Matches(name, p)).ToList();
        if (matches.Count == 0)
        {
            return new CloseAppPlan(CloseOutcome.NotRunning, null, name + " is not running.");
        }

        var protectedMatches = matches.Where(p => ProtectedProcesses.Contains(p.ProcessName)).ToList();
        var candidates = matches.Where(p => !ProtectedProcesses.Contains(p.ProcessName)).ToList();
        if (candidates.Count == 0)
        {
            var first = protectedMatches[0];
            return new CloseAppPlan(CloseOutcome.Protected, first, "I won't close " + first.ProcessName + ". It is part of Windows or Ayn.");
        }

        var windowed = candidates.Where(p => p.HasWindow).ToList();
        if (windowed.Count == 0)
        {
            var first = candidates[0];
            return new CloseAppPlan(CloseOutcome.NoWindow, first, first.ProcessName + " is running but has no window to close.");
        }

        return new CloseAppPlan(CloseOutcome.Close, windowed[0], "Closing " + windowed[0].ProcessName + ".") { Targets = windowed };
    }

    /// <summary>One line for the log: what is running, what matched, and the outcome. Names only, never window titles.</summary>
    public static string Describe(string query, IEnumerable<RunningApp> running, CloseAppPlan plan)
    {
        var list = (running ?? Array.Empty<RunningApp>()).ToList();
        var withWindows = list.Where(p => p.HasWindow).Select(p => p.ProcessName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n).ToList();
        var head = "PC close: target " + AppMatcher.Key(query) + ", inspected " + list.Count + " processes, " + withWindows.Count + " with windows";
        var outcome = plan.Outcome switch
        {
            CloseOutcome.Close => "matched " + string.Join(", ", plan.Targets.Select(t => t.ProcessName + " pid " + t.Pid + (t.HasWindow ? " (window)" : ""))),
            CloseOutcome.Protected => "refused, protected process " + (plan.App?.ProcessName ?? ""),
            CloseOutcome.NoWindow => "matched " + (plan.App?.ProcessName ?? "") + " but it has no window",
            _ => "no running process matches",
        };
        var running2 = withWindows.Count == 0 ? "" : ". Windows open: " + string.Join(", ", withWindows.Take(15));
        return head + "; " + outcome + running2 + ".";
    }
}
