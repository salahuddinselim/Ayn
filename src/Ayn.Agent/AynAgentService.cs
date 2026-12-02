using Ayn.Agent.Inference;
using System.Text;

namespace Ayn.Agent;

public sealed record AgentConfig
{
    public string Model { get; set; } = "";
    public int MaxToolRounds { get; set; } = 4;
    public bool PlanMode { get; set; }
    public string? Goal { get; set; }
}

public sealed class AynAgentService
{
    private readonly IInferenceProvider _llm;
    private readonly AynToolRegistry _tools;
    private readonly AynSessionStore _sessions;
    private readonly AgentConfig _config;

    public AynAgentService(IInferenceProvider llm, AynToolRegistry tools, AynSessionStore sessions, AgentConfig? config = null)
    {
        _llm = llm;
        _tools = tools;
        _sessions = sessions;
        _config = config ?? new AgentConfig();
    }

    public AgentConfig Config => _config;

    /// <param name="onToken">Called with each text chunk as the model produces it.</param>
    /// <param name="recordUserTurn">False when retrying the same user message, so it is not stored twice.</param>
    /// <remarks>
    /// If generation is cancelled or fails, the text produced so far is stored as an assistant turn marked
    /// "[interrupted]" and the exception is rethrown. The session therefore stays consistent for the next request.
    /// </remarks>
    public async Task<AgentTurn> RunAsync(string sessionId, string userInput,
        IReadOnlyList<string>? context = null, CancellationToken ct = default,
        Action<string>? onToken = null, bool recordUserTurn = true)
    {
        var messages = new List<AynMessage>();
        if (_config.PlanMode)
            messages.Add(new AynMessage("system", "Plan mode: describe the steps before acting."));
        if (!string.IsNullOrEmpty(_config.Goal))
            messages.Add(new AynMessage("system", "Active goal: " + _config.Goal));
        if (context is not null)
        {
            foreach (var item in context)
            {
                var safe = SensitiveDataGate.SanitizeForContext(item);
                if (!string.Equals(safe, "[masked clipboard content]", StringComparison.Ordinal))
                    messages.Add(new AynMessage("context", safe));
            }
        }
        foreach (var turn in _sessions.Recent(sessionId))
            messages.Add(new AynMessage(turn.Role, turn.Content));
        messages.Add(new AynMessage("user", userInput));
        if (recordUserTurn)
            _sessions.Append(sessionId, "user", userInput);

        var output = new StringBuilder();
        try
        {
            var toolCalls = new List<ToolCall>();
            for (var round = 0; round <= _config.MaxToolRounds; round++)
            {
                var chunkText = new StringBuilder();
                await foreach (var chunk in _llm.StreamChatAsync(messages, new InferenceOptions(), ct).ConfigureAwait(false))
                {
                    ct.ThrowIfCancellationRequested();
                    chunkText.Append(chunk);
                    output.Append(chunk);
                    onToken?.Invoke(chunk);
                }

                var text = chunkText.ToString();
                if (!ToolCallParser.TryParse(text, out var call)) break;
                if (call.Name.Equals("finish", StringComparison.OrdinalIgnoreCase)) break;
                toolCalls.Add(call);
                var result = await _tools.InvokeAsync(call, ct).ConfigureAwait(false);
                messages.Add(new AynMessage("assistant", text));
                messages.Add(new AynMessage("tool", SensitiveDataGate.SanitizeForContext(result)));
                output.AppendLine();
            }

            _sessions.Append(sessionId, "assistant", output.ToString());
            _sessions.CompactIfNeeded(sessionId);
            return new AgentTurn(output.ToString(), toolCalls, toolCalls.Count > 0);
        }
        catch (Exception)
        {
            var partial = output.ToString();
            _sessions.Append(sessionId, "assistant",
                partial.Length > 0 ? partial.TrimEnd() + "\n[interrupted]" : "[interrupted]");
            throw;
        }
    }
}

public interface IAynVoice
{
    Task SpeakAsync(string text, CancellationToken ct = default);
}

/// <summary>
/// CPU Kokoro TTS. The 82M ONNX model is loaded lazily on a background thread;
/// idle overhead is a single uninitialized Lazy until the first spoken reply.
/// </summary>
public sealed class KokoroCpuVoice : IAynVoice, IDisposable
{
    private readonly Lazy<object> _tts;
    private bool _disposed;

    public KokoroCpuVoice()
    {
        _tts = new Lazy<object>(() => KokoroSharp.KokoroTTS.LoadModel(),
            System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public async Task SpeakAsync(string text, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var tts = (KokoroSharp.KokoroTTS)_tts.Value;
        var voice = KokoroSharp.KokoroVoiceManager.GetVoice("af_heart");
        await Task.Run(() => tts.SpeakFast(text, voice), ct).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_tts.IsValueCreated && _tts.Value is IDisposable disposable) disposable.Dispose();
    }
}
