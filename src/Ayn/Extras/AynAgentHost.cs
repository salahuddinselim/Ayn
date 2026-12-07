using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Ayn.Agent;
using WindowsBuddy.BuddyCapsule.Core;
using WindowsBuddy.Services;

namespace WindowsBuddy.Extras;

/// <summary>
/// Wires the CPU-only agent to Ayn's local services. Voice is lazily created;
/// Kokoro is used normally and System.Speech is used on battery power.
/// </summary>
public sealed class AynAgentHost : IDisposable
{
    private readonly AynAgentService _agent;
    private readonly AynToolRegistry _tools = new();
    private readonly KokoroCpuVoice _kokoro = WindowsBuddy.Extras.AiModels.VoiceSpeaker.NaturalVoice;
    private readonly SystemSpeechVoice _fallback = new();
    private readonly AynSessionStore _sessions;
    private readonly string _dataDir;
    private bool _disposed;

    public static AynAgentHost? Instance { get; private set; }

    /// <summary>Must return true from an explicit user click before powershell_sandbox runs.</summary>
    public Func<string, bool> ApprovalGate { get; set; } = _ => false;

    public bool VoiceEnabled { get; set; }

    private AynAgentHost()
    {
        _dataDir = Path.Combine(AppPaths.DataDir, "agent");
        Directory.CreateDirectory(_dataDir);
        _sessions = new AynSessionStore(Path.Combine(_dataDir, "sessions.db"));
        RegisterTools();
        _agent = new AynAgentService(WindowsBuddy.Extras.AiModels.AppInference.Provider, _tools, _sessions);
    }

    // The agent is created on the first AI request, never during application startup.
    // LazyService shares one initialization between concurrent callers and retries after failure.
    private static readonly Ayn.Agent.LazyService<AynAgentHost> Lazy = new(
        ct => Task.Run(() => Create(ct), ct),
        host => { host.Dispose(); return ValueTask.CompletedTask; });

    public static Task<AynAgentHost> GetAsync(CancellationToken ct = default) => Lazy.GetAsync(ct);

    public static Ayn.Agent.LazyServiceState LifecycleState => Lazy.State;

    /// <summary>Stops the agent if it was started. Safe to call when it never started.</summary>
    public static ValueTask ShutdownAsync() => Lazy.DisposeAsync();

    private static AynAgentHost Create(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var host = new AynAgentHost
        {
            ApprovalGate = command => CapsuleWindow.Instance?.AskSandboxApproval(command) ?? false
        };
        Instance = host;
        return host;
    }

    /// <summary>The agent used by the Assistant tab (created lazily through <see cref="GetAsync"/>).</summary>
    public AynAgentService Agent => _agent;

    public Task<AgentTurn> AskAsync(string input, CancellationToken ct = default)
        => _agent.RunAsync("notch", input, BuildContext(), ct);

    public async Task SlashAsync(string input, CancellationToken ct = default)
    {
        if (!SlashCommandParser.TryParse(input, out var command)) return;
        switch (command.Name)
        {
            case "plan":
                _agent.Config.PlanMode = true;
                _agent.Config.Goal = command.Argument;
                break;
            case "status":
                AynNudgeService.Instance.Show("agent-status", "Ayn agent",
                    $"Model: {_agent.Config.Model} · Plan: {_agent.Config.PlanMode}", AynNudgePriority.Ai);
                break;
            case "voice":
                VoiceEnabled = !VoiceEnabled;
                break;
            case "note":
                File.AppendAllText(Path.Combine(_dataDir, "notes.md"), command.Argument + Environment.NewLine);
                break;
            case "todo":
                AddTodo(command.Argument);
                break;
            default:
                await AskAsync(input, ct).ConfigureAwait(false);
                break;
        }
    }

    public async Task SpeakAsync(string text, CancellationToken ct = default)
    {
        if (!VoiceEnabled) return;
        var onBattery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;
        var voice = onBattery || !_kokoro.IsReady ? _fallback : (IAynVoice)_kokoro;
        await voice.SpeakAsync(text, ct).ConfigureAwait(false);
    }

    private void RegisterTools()
    {
        Register("todo_manage", "Add or list local to-dos", "{\"type\":\"object\",\"properties\":{\"action\":{\"type\":\"string\"},\"text\":{\"type\":\"string\"}}}",
            (args, _) =>
            {
                var action = ReadString(args, "action");
                if (action == "list") return Task.FromResult(File.Exists(TodoPath) ? File.ReadAllText(TodoPath) : "[]");
                AddTodo(ReadString(args, "text"));
                return Task.FromResult("ok");
            }, hasSideEffects: true);
        Register("notes_capture", "Append a note", "{\"type\":\"object\",\"properties\":{\"text\":{\"type\":\"string\"}}}",
            (args, _) =>
            {
                var text = ReadString(args, "text");
                File.AppendAllText(Path.Combine(_dataDir, "notes.md"), SensitiveDataGate.SanitizeForContext(text) + Environment.NewLine);
                return Task.FromResult("ok");
            }, hasSideEffects: true);
        Register("notes_search", "Search local notes", "{\"type\":\"object\",\"properties\":{\"query\":{\"type\":\"string\"}}}",
            (args, _) =>
            {
                var path = Path.Combine(_dataDir, "notes.md");
                if (!File.Exists(path)) return Task.FromResult("[]");
                var query = ReadString(args, "query");
                var hits = File.ReadAllLines(path).Where(l => l.Contains(query, StringComparison.OrdinalIgnoreCase)).Take(10);
                return Task.FromResult(JsonSerializer.Serialize(hits));
            });
        Register("clipboard_search", "Clipboard search (metadata only; masked content is never exposed)",
            "{\"type\":\"object\"}",
            (_, _) => Task.FromResult("{\"items\":0,\"note\":\"clipboard text is masked for the agent\"}"));
        Register("routine_status", "Read routine watchdog gauges", "{\"type\":\"object\"}",
            (_, _) => Task.FromResult(JsonSerializer.Serialize(RoutineWatchdogHost.Instance?.Snapshot)));
        Register("system_stats", "Read non-sensitive system statistics", "{\"type\":\"object\"}",
            (_, _) => Task.FromResult(JsonSerializer.Serialize(new
            {
                processors = Environment.ProcessorCount,
                managedMemoryMb = GC.GetTotalMemory(false) / 1048576,
                cpuOnly = true
            })));
        Register("get_unread_emails", "Read the latest unread Gmail messages (sender, subject, time, snippet)",
            "{\"type\":\"object\",\"properties\":{\"limit\":{\"type\":\"integer\",\"description\":\"How many messages\"}}}",
            async (args, ct) =>
            {
                int limit = args.ValueKind == JsonValueKind.Object && args.TryGetProperty("limit", out var v)
                    && v.TryGetInt32(out var n) ? Math.Clamp(n, 1, 25) : 5;
                var snapshot = await GmailImapService.Instance.SyncAsync(false, ct);
                var items = snapshot.Latest.Where(m => m.IsUnread).Take(limit)
                    .Select(m => new { m.From, m.Subject, m.Date, m.Snippet, m.Id });
                return JsonSerializer.Serialize(new { unread = snapshot.Unread, cached = snapshot.FromCache, items });
            });
        Register("summarize_inbox", "Bulleted briefing of unread mail and action items",
            "{\"type\":\"object\"}",
            async (_, ct) => await AiModels.AssistantTools.SummarizeInboxAsync(ct));
        Register("get_today_calendar_events", "Today's events from the private iCal calendar",
            "{\"type\":\"object\"}",
            async (_, ct) => await AiModels.AssistantTools.TodayEventsAsync(ct));
        Register("get_upcoming_calendar_events", "Calendar events in the next N days",
            "{\"type\":\"object\",\"properties\":{\"days\":{\"type\":\"integer\"}}}",
            async (args, ct) =>
            {
                int days = args.ValueKind == JsonValueKind.Object && args.TryGetProperty("days", out var v)
                    && v.TryGetInt32(out var n) ? Math.Clamp(n, 1, 30) : 7;
                return await AiModels.AssistantTools.UpcomingEventsAsync(days, ct);
            });
        Register("get_morning_briefing", "Calendar, unread mail, to-dos, next Salat and weather in one card",
            "{\"type\":\"object\"}",
            async (_, ct) => await AiModels.AssistantTools.MorningBriefingAsync(ct));
        Register("powershell_sandbox", "Read-only PowerShell command (requires explicit notch approval)",
            "{\"type\":\"object\",\"properties\":{\"command\":{\"type\":\"string\"}}}",
            (args, _) =>
            {
                var command = ReadString(args, "command");
                if (!SandboxCommandValidator.IsAllowed(command))
                    return Task.FromResult("{\"error\":\"command rejected by allow-list\"}");
                if (!ApprovalGate(command))
                    return Task.FromResult("{\"error\":\"approval denied\"}");
                var psi = new ProcessStartInfo("powershell.exe")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                psi.ArgumentList.Add("-NoProfile");
                psi.ArgumentList.Add("-NonInteractive");
                psi.ArgumentList.Add("-Command");
                psi.ArgumentList.Add(command);
                var ok = SafeProcessRunner.Run(psi, 5000, out var stdout, out var stderr);
                return Task.FromResult(ok ? SensitiveDataGate.SanitizeForContext(stdout) : "{\"error\":\"timeout\"}");
            }, hasSideEffects: true);
    }

    private void Register(string name, string description, string schema,
        Func<JsonElement, CancellationToken, Task<string>> invoke, bool hasSideEffects = false)
    {
        using var doc = JsonDocument.Parse(schema);
        _tools.Register(new AynTool(name, description, doc.RootElement.Clone(), invoke, hasSideEffects));
    }

    private static string ReadString(JsonElement args, string name)
        => args.ValueKind == JsonValueKind.Object &&
           args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    private string TodoPath => Path.Combine(_dataDir, "todo.json");

    private void AddTodo(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var list = File.Exists(TodoPath) ? File.ReadAllText(TodoPath) : "[]";
        using var doc = JsonDocument.Parse(list);
        var items = doc.RootElement.EnumerateArray().Select(e => e.GetString() ?? "").ToList();
        items.Add(SensitiveDataGate.SanitizeForContext(text));
        File.WriteAllText(TodoPath, JsonSerializer.Serialize(items));
    }

    private static IReadOnlyList<string> BuildContext()
    {
        // Deliberately no clipboard text: masked/sensitive clipboard content
        // must never enter the LLM context.
        return new[] { "Local CPU agent. No clipboard content is attached." };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _kokoro.Dispose();
        _fallback.Dispose();
        _sessions.Dispose();
        Instance = null;
    }

    private sealed class SystemSpeechVoice : IAynVoice, IDisposable
    {
        private readonly Lazy<SpeechSynthesizer> _synthesizer =
            new(() => new SpeechSynthesizer(), System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);
        private bool _disposed;

        public Task SpeakAsync(string text, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            var synthesizer = _synthesizer.Value;
            synthesizer.SpeakAsyncCancelAll();
            synthesizer.Speak(text);
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_synthesizer.IsValueCreated) _synthesizer.Value.Dispose();
        }
    }
}
