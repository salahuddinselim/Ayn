using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ayn.Agent;

public sealed record AynMessage(string Role, string Content);

public sealed record AynTool(
    string Name,
    string Description,
    JsonElement ParametersSchema,
    Func<JsonElement, CancellationToken, Task<string>> Invoke,
    bool HasSideEffects = false);

public sealed record ToolCall(string Name, JsonElement Arguments);

public sealed record AgentTurn(
    string Text,
    IReadOnlyList<ToolCall> ToolCalls,
    bool UsedTool);

public static class SlashCommandParser
{
    public static bool TryParse(string input, out SlashCommand command)
    {
        var text = (input ?? "").Trim();
        if (!text.StartsWith('/'))
        {
            command = default!;
            return false;
        }
        var split = text.IndexOfAny(new[] { ' ', '\t' });
        var name = split < 0 ? text[1..] : text[1..split];
        var argument = split < 0 ? "" : text[(split + 1)..].Trim();
        command = new SlashCommand(name.ToLowerInvariant(), argument);
        return true;
    }
}

public sealed record SlashCommand(string Name, string Argument)
{
    public bool RequiresApproval => Name is "plan" or "voice";
}

public static class SensitiveDataGate
{
    private static readonly string[] Markers =
    {
        "password", "passwd", "api_key", "apikey", "secret", "token", "bearer ",
        "private_key", "credential", "authorization:"
    };

    public static bool IsSensitive(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        return Markers.Any(m => text.Contains(m, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Applies to clipboard text before it can enter LLM context or FTS5.</summary>
    public static string SanitizeForContext(string text)
        => IsSensitive(text) ? "[masked clipboard content]" : text;
}

public sealed class AynToolRegistry
{
    private readonly Dictionary<string, AynTool> _tools = new(StringComparer.OrdinalIgnoreCase);

    public void Register(AynTool tool) => _tools[tool.Name] = tool;

    public bool TryGet(string name, out AynTool tool) => _tools.TryGetValue(name, out tool!);

    public IReadOnlyCollection<AynTool> All => _tools.Values.ToArray();

    public async Task<string> InvokeAsync(ToolCall call, CancellationToken ct)
    {
        if (!TryGet(call.Name, out var tool)) return "{\"error\":\"unknown tool\"}";
        return await tool.Invoke(call.Arguments, ct).ConfigureAwait(false);
    }
}

public sealed class ToolCallParser
{
    /// <summary>
    /// Parses a fenced or bare JSON tool call emitted by a local model.
    /// Malformed output is treated as plain text, never executed.
    /// </summary>
    public static bool TryParse(string text, out ToolCall call)
    {
        call = default!;
        // The whole reply must be the call (bare, or one fenced block). A call buried inside prose,
        // or quoted from injected content, stays text.
        var json = Unfence(text.Trim());
        if (json.Length < 2 || json[0] != '{' || json[^1] != '}') return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return false;
            if (!root.TryGetProperty("tool", out var name) || name.ValueKind != JsonValueKind.String) return false;
            if (!root.TryGetProperty("arguments", out var args)) return false;
            call = new ToolCall(name.GetString()!, args.Clone());
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string Unfence(string text)
    {
        if (!text.StartsWith("```", StringComparison.Ordinal) || !text.EndsWith("```", StringComparison.Ordinal) || text.Length < 6)
            return text;
        var inner = text[3..^3];
        var newline = inner.IndexOf('\n');
        if (newline < 0) return inner.Trim();
        var info = inner[..newline].Trim();
        return info.Length == 0 || info.Equals("json", StringComparison.OrdinalIgnoreCase)
            ? inner[(newline + 1)..].Trim()
            : text;
    }
}

public sealed class AynVoiceException : Exception
{
    public AynVoiceException(string message, Exception inner) : base(message, inner) { }
}
