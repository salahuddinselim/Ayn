using System.Runtime.CompilerServices;

namespace Ayn.Agent.Inference;

/// <summary>
/// The provider the app uses. Each request checks the selected model, loads it if needed, and streams the reply from the
/// runtime. Chat and voice both use this one class.
/// </summary>
public sealed class RuntimeInferenceProvider : IInferenceProvider
{
    private readonly InferenceRuntimeManager _runtime;
    private readonly Func<string?> _selectModel;
    private readonly ModelPathRules _rules;
    private readonly int _contextTokens;
    private readonly Func<RuntimeBackend> _preferred;

    public RuntimeInferenceProvider(InferenceRuntimeManager runtime, Func<string?> selectModel, ModelPathRules rules, int contextTokens = 2048, Func<RuntimeBackend>? preferred = null)
    {
        _runtime = runtime;
        _selectModel = selectModel;
        _rules = rules;
        _contextTokens = contextTokens;
        _preferred = preferred ?? (() => RuntimeBackend.Cpu);
    }

    public async IAsyncEnumerable<string> StreamChatAsync(
        IReadOnlyList<AynMessage> messages, InferenceOptions options, [EnumeratorCancellation] CancellationToken ct)
    {
        string modelPath = _rules.Validate(_selectModel());
        Uri address = await _runtime.EnsureLoadedAsync(modelPath, _contextTokens, _preferred(), ct).ConfigureAwait(false);
        using var inner = new LlamaCppInferenceProvider(address, Path.GetFileNameWithoutExtension(modelPath), apiKey: _runtime.ApiKey);
        await foreach (var piece in inner.StreamChatAsync(messages, options, ct).ConfigureAwait(false))
        {
            yield return piece;
        }
    }
}
