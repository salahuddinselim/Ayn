using System.Runtime.CompilerServices;
using System.Text;
using OllamaSharp;
using OllamaSharp.Models;

namespace Ayn.Agent;

/// <summary>Minimal streaming LLM contract so the agent loop can be tested without Ollama.</summary>
public interface IAynLlm
{
    IAsyncEnumerable<string> StreamAsync(IReadOnlyList<AynMessage> messages, string model,
        CancellationToken ct);
}

/// <summary>
/// Local, CPU-only Ollama client. Ollama is configured with OLLAMA_NUM_GPU=0 by Ayn;
/// no GPU runtime dependency exists in this assembly.
/// </summary>
public sealed class OllamaLlm : IAynLlm, IDisposable
{
    public const string DefaultEndpoint = "http://localhost:11434";
    public static readonly string[] CpuModels =
        { "qwen3.5:4b", "gemma4:e2b", "qwen2.5-coder:3b" };

    private readonly OllamaApiClient _client;
    private bool _disposed;

    public OllamaLlm(string endpoint = DefaultEndpoint)
    {
        _client = new OllamaApiClient(new Uri(endpoint));
    }

    public async IAsyncEnumerable<string> StreamAsync(IReadOnlyList<AynMessage> messages, string model,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var prompt = new StringBuilder();
        foreach (var message in messages)
            prompt.Append(message.Role).Append(": ").AppendLine(message.Content);

        var request = new GenerateRequest
        {
            Model = model,
            Prompt = prompt.ToString(),
            Stream = true
        };

        await foreach (var chunk in _client.GenerateAsync(request, ct).ConfigureAwait(false))
        {
            var text = chunk?.Response;
            if (!string.IsNullOrEmpty(text))
                yield return text;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        (_client as IDisposable)?.Dispose();
    }
}
