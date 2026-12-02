namespace Ayn.Agent.Inference;

/// <summary>Generation settings for one reply.</summary>
public sealed record InferenceOptions(int MaxTokens = 256, double Temperature = 0.7);

/// <summary>
/// The one contract every Ayn feature uses to talk to a language model (chat, voice, agent). The
/// implementation behind it is llama.cpp, but callers never see that.
/// </summary>
public interface IInferenceProvider
{
    /// <summary>Streams the reply text as it is generated. Stops when the reply ends or <paramref name="ct"/> is cancelled.</summary>
    IAsyncEnumerable<string> StreamChatAsync(IReadOnlyList<AynMessage> messages, InferenceOptions options, CancellationToken ct);
}

/// <summary>Why an inference request failed. Each kind maps to one specific message and recovery step.</summary>
public enum InferenceErrorKind
{
    RuntimeMissing,
    RuntimeFailedToStart,
    RuntimeCrashed,
    RuntimeNotRunning,
    ModelMissing,
    InvalidModel,
    ModelLoading,
    InsufficientMemory,
    BackendUnavailable,
    InferenceFailed,
    Cancelled,
    ApiFailed,
}

/// <summary>A failure with a known cause. The message is safe to show the user: it never contains the prompt.</summary>
public sealed class InferenceException : Exception
{
    public InferenceException(InferenceErrorKind kind, string message, Exception? inner = null)
        : base(message, inner)
    {
        Kind = kind;
    }

    public InferenceErrorKind Kind { get; }
}
