using Ayn.Agent.Inference;
using System.Text;

namespace Ayn.Agent;

/// <summary>The part of the agent the chat needs. <see cref="AynAgentService"/> satisfies it through an adapter.</summary>
public interface IChatAgent
{
    Task<string> RunAsync(string conversationId, string text, Action<string> onToken,
        bool recordUserTurn, CancellationToken ct);
}

public enum ChatState
{
    /// <summary>No conversation is open.</summary>
    Empty,
    /// <summary>A conversation is open and idle.</summary>
    Ready,
    /// <summary>The agent is being started for the first message.</summary>
    Initializing,
    /// <summary>The model is producing a reply.</summary>
    Generating,
    /// <summary>The last turn failed. Retry is available and the user's message is kept.</summary>
    Failed,
    /// <summary>The user stopped generation. The partial reply is kept.</summary>
    Cancelled,
    /// <summary>Local history could not be written. Nothing is discarded silently.</summary>
    PersistenceFailed
}

/// <summary>
/// UI-independent chat logic: conversation state, lazy agent startup, streaming, stop, retry, and local history.
/// The WPF tab only renders this controller.
/// </summary>
public sealed class ChatController : IAsyncDisposable
{
    public const int DefaultWindow = 100;

    private readonly ChatStore _store;
    private readonly LazyService<IChatAgent> _agent;
    private readonly object _gate = new();
    private readonly List<ChatMessage> _messages = new();

    private ChatState _state = ChatState.Empty;
    private string? _conversationId;
    private string? _pendingText;
    private bool _busy;
    private bool _agentEnteredRun;
    private bool _disposed;
    private CancellationTokenSource? _cts;

    public ChatController(ChatStore store, Func<CancellationToken, Task<IChatAgent>> agentFactory)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _agent = new LazyService<IChatAgent>(agentFactory ?? throw new ArgumentNullException(nameof(agentFactory)));
    }

    public event Action? Changed;
    public event Action<string>? TokenReceived;

    public ChatState State { get { lock (_gate) return _state; } }
    public string? CurrentConversationId { get { lock (_gate) return _conversationId; } }
    public string? LastError { get; private set; }
    public LazyServiceState AgentState => _agent.State;

    /// <summary>A copy of the loaded window (at most <see cref="DefaultWindow"/> messages by default).</summary>
    public IReadOnlyList<ChatMessage> Messages { get { lock (_gate) return _messages.ToList(); } }

    public IReadOnlyList<ChatConversation> Conversations() => _store.ListConversations();

    public string NewConversation()
    {
        lock (_gate)
        {
            ThrowIfBusy();
            _conversationId = _store.CreateConversation();
            _messages.Clear();
            _pendingText = null;
            LastError = null;
            _state = ChatState.Ready;
        }
        Changed?.Invoke();
        return _conversationId!;
    }

    /// <summary>
    /// Saves one spoken exchange (what the user said and Ayn's answer) into the open conversation, so it can be read
    /// in the chat. Nothing is saved while a typed reply is being generated. Returns false when it was not saved.
    /// </summary>
    public bool RecordExchange(string userText, string assistantText)
    {
        string conversationId;
        lock (_gate)
        {
            if (_disposed || _busy) return false;
            _conversationId ??= _store.CreateConversation();
            conversationId = _conversationId;
        }

        string userId = NewId();
        if (!TryPersist(conversationId, userId, "user", userText, "complete")) return false;
        lock (_gate)
            _messages.Add(new ChatMessage(userId, "user", userText, "complete", DateTimeOffset.UtcNow));
        TryPersist(conversationId, NewId(), "assistant", assistantText, "complete");
        Changed?.Invoke();
        return true;
    }

    public void OpenConversation(string conversationId, int window = DefaultWindow)
    {
        lock (_gate)
        {
            ThrowIfBusy();
            _conversationId = conversationId;
            _messages.Clear();
            _messages.AddRange(_store.LoadMessages(conversationId, window));
            _pendingText = null;
            LastError = null;
            _state = ChatState.Ready;
        }
        Changed?.Invoke();
    }

    public void DeleteConversation(string conversationId)
    {
        lock (_gate)
        {
            ThrowIfBusy();
            _store.DeleteConversation(conversationId);
            if (_conversationId == conversationId)
            {
                _conversationId = null;
                _messages.Clear();
                _pendingText = null;
                LastError = null;
                _state = ChatState.Empty;
            }
        }
        Changed?.Invoke();
    }

    /// <summary>Sends a message. Returns true when a reply completed. Empty input and sends during a turn are ignored.</summary>
    public async Task<bool> SendAsync(string text, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;

        string conversationId;
        string messageId = NewId();
        lock (_gate)
        {
            if (_disposed || _busy) return false;
            _busy = true;
            LastError = null;
            if (_conversationId is null)
                _conversationId = _store.CreateConversation();
            conversationId = _conversationId;
        }

        try
        {
            if (!TryPersist(conversationId, messageId, "user", text, "complete"))
                return false;
            lock (_gate)
            {
                _messages.Add(new ChatMessage(messageId, "user", text, "complete", DateTimeOffset.UtcNow));
                _pendingText = text;
                _agentEnteredRun = false;
            }
            Changed?.Invoke();
            return await RunTurnAsync(conversationId, text, recordUserTurn: true, ct);
        }
        finally
        {
            lock (_gate) _busy = false;
        }
    }

    /// <summary>Retries the failed turn with the same user message. The message is never stored twice.</summary>
    public async Task<bool> RetryAsync(CancellationToken ct = default)
    {
        string text, conversationId;
        bool record;
        lock (_gate)
        {
            if (_disposed || _busy || _state != ChatState.Failed || _pendingText is null || _conversationId is null)
                return false;
            _busy = true;
            LastError = null;
            text = _pendingText;
            conversationId = _conversationId;
            // If the agent already recorded this turn before failing, recording it again would duplicate it.
            record = !_agentEnteredRun;
        }

        try
        {
            return await RunTurnAsync(conversationId, text, record, ct);
        }
        finally
        {
            lock (_gate) _busy = false;
        }
    }

    /// <summary>Cancels the reply in progress. The partial text is kept and marked cancelled.</summary>
    public void StopGeneration()
    {
        lock (_gate) _cts?.Cancel();
    }

    private async Task<bool> RunTurnAsync(string conversationId, string text, bool recordUserTurn, CancellationToken ct)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var reply = new StringBuilder();
        bool generating = false;
        lock (_gate)
        {
            _cts = cts;
            _state = ChatState.Initializing;
        }
        Changed?.Invoke();

        try
        {
            var agent = await _agent.GetAsync(cts.Token);
            lock (_gate)
            {
                _state = ChatState.Generating;
                _agentEnteredRun = true;
            }
            generating = true;
            Changed?.Invoke();

            var final = await agent.RunAsync(conversationId, text, token =>
            {
                reply.Append(token);
                TokenReceived?.Invoke(token);
            }, recordUserTurn, cts.Token);

            if (!TryPersist(conversationId, NewId(), "assistant", final, "complete"))
                return false;
            lock (_gate)
            {
                _state = ChatState.Ready;
                _pendingText = null;
            }
            return true;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            if (generating) TryPersist(conversationId, NewId(), "assistant", reply.ToString(), "cancelled");
            lock (_gate) _state = ChatState.Cancelled;
            return false;
        }
        catch (Exception ex)
        {
            if (generating && reply.Length > 0)
                TryPersist(conversationId, NewId(), "assistant", reply.ToString(), "failed");
            lock (_gate)
            {
                _state = ChatState.Failed;
                LastError = Describe(ex, generating);
            }
            return false;
        }
        finally
        {
            lock (_gate)
            {
                _cts = null;
            }
            cts.Dispose();
            Changed?.Invoke();
        }
    }

    /// <summary>Writes one message. On failure the state becomes <see cref="ChatState.PersistenceFailed"/>.</summary>
    private bool TryPersist(string conversationId, string messageId, string role, string content, string status)
    {
        try
        {
            _store.AppendMessage(conversationId, messageId, role, content, status);
            if (role == "assistant")
            {
                lock (_gate)
                    _messages.Add(new ChatMessage(messageId, role, content, status, DateTimeOffset.UtcNow));
            }
            return true;
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                _state = ChatState.PersistenceFailed;
                LastError = "Local history could not be saved (" + ex.GetType().Name + "). Your message is still in the box.";
            }
            return false;
        }
    }

    private static string Describe(Exception ex, bool generating)
    {
        if (!generating) return "The AI agent could not start: " + ex.Message;
        return InferenceDiagnostics.Describe(ex);
    }

    private void ThrowIfBusy()
    {
        if (_busy) throw new InvalidOperationException("Stop the current reply before changing conversations.");
    }

    private static string NewId() => Guid.NewGuid().ToString("N");

    public async ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _cts?.Cancel();
        }
        await _agent.DisposeAsync().ConfigureAwait(false);
    }
}
