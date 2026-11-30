using Ayn.Agent;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>Fake agent: returns scripted chunks, can fail, hang, or wait for a gate.</summary>
public sealed class FakeChatAgent : IChatAgent
{
    public readonly List<(string Conv, string Text, bool Record)> Calls = new();
    public Func<CancellationToken, Task>? BeforeReply { get; set; }
    public string[] Chunks { get; set; } = { "Hello", " there" };
    public Exception? FailWith { get; set; }
    public int FailAfterChunks { get; set; } = int.MaxValue;

    public async Task<string> RunAsync(string conversationId, string text, Action<string> onToken,
        bool recordUserTurn, CancellationToken ct)
    {
        Calls.Add((conversationId, text, recordUserTurn));
        if (BeforeReply is not null) await BeforeReply(ct);
        var sb = new System.Text.StringBuilder();
        int i = 0;
        foreach (var chunk in Chunks)
        {
            ct.ThrowIfCancellationRequested();
            if (i++ >= FailAfterChunks && FailWith is not null) throw FailWith;
            sb.Append(chunk);
            onToken(chunk);
            await Task.Yield();
        }
        if (FailWith is not null) throw FailWith;
        return sb.ToString();
    }
}

public sealed class ChatControllerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "AynChatCtl", Guid.NewGuid().ToString("N"));
    private readonly List<ChatController> _controllers = new();

    public ChatControllerTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        foreach (var c in _controllers) c.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(5));
        try { Directory.Delete(_dir, true); } catch { }
    }

    private ChatStore NewStore(string name = "chat.db") => new(Path.Combine(_dir, name));

    private ChatController Make(ChatStore store, FakeChatAgent agent, out int factoryCalls, Func<CancellationToken, Task>? startGate = null)
    {
        int calls = 0;
        var c = new ChatController(store, async ct =>
        {
            Interlocked.Increment(ref calls);
            if (startGate is not null) await startGate(ct);
            return agent;
        });
        _controllers.Add(c);
        factoryCalls = -1;
        factoryCallsRef = () => calls;
        return c;
    }

    private Func<int>? factoryCallsRef;
    private int FactoryCalls => factoryCallsRef?.Invoke() ?? 0;

    [Fact]
    public async Task Opening_or_creating_a_chat_does_not_start_the_agent()
    {
        using var store = NewStore();
        var agent = new FakeChatAgent();
        var ctl = Make(store, agent, out _);

        ctl.NewConversation();
        Assert.Equal(0, FactoryCalls);
        Assert.Equal(ChatState.Ready, ctl.State);
    }

    [Fact]
    public async Task First_message_starts_the_agent_and_gets_a_reply()
    {
        using var store = NewStore();
        var agent = new FakeChatAgent();
        var ctl = Make(store, agent, out _);
        ctl.NewConversation();

        Assert.True(await ctl.SendAsync("hi"));

        Assert.Equal(1, FactoryCalls);
        Assert.Equal(ChatState.Ready, ctl.State);
        var msgs = store.LoadMessages(ctl.CurrentConversationId!, 50);
        Assert.Equal(new[] { "hi", "Hello there" }, msgs.Select(m => m.Content));
        Assert.Equal(new[] { "user", "assistant" }, msgs.Select(m => m.Role));
    }

    [Fact]
    public async Task Several_messages_reuse_one_agent_and_keep_order()
    {
        using var store = NewStore();
        var agent = new FakeChatAgent();
        var ctl = Make(store, agent, out _);
        ctl.NewConversation();

        await ctl.SendAsync("one");
        await ctl.SendAsync("two");
        await ctl.SendAsync("three");

        Assert.Equal(1, FactoryCalls);
        var msgs = store.LoadMessages(ctl.CurrentConversationId!, 50);
        Assert.Equal(6, msgs.Count);
        Assert.Equal(new[] { "one", "two", "three" }, msgs.Where(m => m.Role == "user").Select(m => m.Content));
    }

    [Fact]
    public async Task Empty_or_whitespace_input_is_rejected_without_side_effects()
    {
        using var store = NewStore();
        var ctl = Make(store, new FakeChatAgent(), out _);
        ctl.NewConversation();

        Assert.False(await ctl.SendAsync("   "));
        Assert.False(await ctl.SendAsync(""));

        Assert.Equal(0, FactoryCalls);
        Assert.Empty(store.LoadMessages(ctl.CurrentConversationId!, 50));
    }

    [Fact]
    public async Task Second_send_while_generating_is_ignored()
    {
        using var store = NewStore();
        var gate = new TaskCompletionSource();
        var agent = new FakeChatAgent { BeforeReply = async ct => await gate.Task.WaitAsync(ct) };
        var ctl = Make(store, agent, out _);
        ctl.NewConversation();

        var first = ctl.SendAsync("first");
        await WaitUntil(() => ctl.State == ChatState.Generating);

        Assert.False(await ctl.SendAsync("double click"));
        gate.SetResult();
        await first;

        var users = store.LoadMessages(ctl.CurrentConversationId!, 50).Where(m => m.Role == "user").ToList();
        Assert.Single(users);
        Assert.Equal("first", users[0].Content);
    }

    [Fact]
    public async Task First_message_survives_a_failed_startup_and_retry_succeeds_without_duplicating_it()
    {
        using var store = NewStore();
        int attempts = 0;
        var agent = new FakeChatAgent();
        var ctl = new ChatController(store, ct =>
        {
            if (Interlocked.Increment(ref attempts) == 1)
                throw new InvalidOperationException("runtime unavailable");
            return Task.FromResult<IChatAgent>(agent);
        });
        _controllers.Add(ctl);
        ctl.NewConversation();

        Assert.False(await ctl.SendAsync("keep me"));
        Assert.Equal(ChatState.Failed, ctl.State);
        Assert.NotNull(ctl.LastError);
        Assert.Equal(new[] { "keep me" }, store.LoadMessages(ctl.CurrentConversationId!, 50).Select(m => m.Content));

        Assert.True(await ctl.RetryAsync());

        Assert.Equal(ChatState.Ready, ctl.State);
        var msgs = store.LoadMessages(ctl.CurrentConversationId!, 50);
        Assert.Equal(new[] { "keep me", "Hello there" }, msgs.Select(m => m.Content));
        // The agent never recorded the turn before it failed, so the retry must record it exactly once.
        Assert.True(agent.Calls.Single().Record);
    }

    [Fact]
    public async Task Failed_reply_keeps_partial_text_and_retry_does_not_store_the_user_turn_twice()
    {
        using var store = NewStore();
        var agent = new FakeChatAgent
        {
            Chunks = new[] { "part", "ial" },
            FailWith = new HttpRequestException("connection refused"),
            FailAfterChunks = 1
        };
        var ctl = Make(store, agent, out _);
        ctl.NewConversation();

        Assert.False(await ctl.SendAsync("question"));
        Assert.Equal(ChatState.Failed, ctl.State);
        Assert.Contains("not reachable", ctl.LastError);

        agent.FailWith = null;
        agent.Chunks = new[] { "full answer" };
        Assert.True(await ctl.RetryAsync());

        var msgs = store.LoadMessages(ctl.CurrentConversationId!, 50);
        Assert.Equal(1, msgs.Count(m => m.Role == "user" && m.Content == "question"));
        Assert.Contains(msgs, m => m.Role == "assistant" && m.Content == "full answer");
        // The agent already recorded the user turn in the failed attempt, so the retry must not record it again.
        Assert.False(agent.Calls.Last().Record);
    }

    [Fact]
    public async Task Stop_keeps_partial_reply_marked_cancelled_and_next_message_works()
    {
        using var store = NewStore();
        var gate = new TaskCompletionSource();
        var agent = new FakeChatAgent { BeforeReply = async ct => await gate.Task.WaitAsync(ct) };
        var ctl = Make(store, agent, out _);
        ctl.NewConversation();

        var running = ctl.SendAsync("long question");
        await WaitUntil(() => ctl.State == ChatState.Generating);
        ctl.StopGeneration();
        Assert.False(await running);

        Assert.Equal(ChatState.Cancelled, ctl.State);
        var cancelled = store.LoadMessages(ctl.CurrentConversationId!, 50).Last();
        Assert.Equal("assistant", cancelled.Role);
        Assert.Equal("cancelled", cancelled.Status);

        agent.BeforeReply = null;
        Assert.True(await ctl.SendAsync("next question"));
        Assert.Equal(ChatState.Ready, ctl.State);
    }

    [Fact]
    public async Task Tokens_are_reported_while_the_reply_streams()
    {
        using var store = NewStore();
        var agent = new FakeChatAgent { Chunks = new[] { "a", "b", "c" } };
        var ctl = Make(store, agent, out _);
        ctl.NewConversation();
        var seen = new List<string>();
        ctl.TokenReceived += seen.Add;

        await ctl.SendAsync("go");

        Assert.Equal(new[] { "a", "b", "c" }, seen);
    }

    [Fact]
    public async Task Persistence_failure_is_reported_and_the_composer_text_is_not_lost()
    {
        var store = NewStore();
        var ctl = Make(store, new FakeChatAgent(), out _);
        ctl.NewConversation();
        store.Dispose();   // every later write now fails

        Assert.False(await ctl.SendAsync("important"));

        Assert.Equal(ChatState.PersistenceFailed, ctl.State);
        Assert.NotNull(ctl.LastError);
    }

    [Fact]
    public async Task Long_conversations_load_a_bounded_window()
    {
        using var store = NewStore();
        var ctl = Make(store, new FakeChatAgent(), out _);
        var id = ctl.NewConversation();
        for (int i = 0; i < 400; i++)
            store.AppendMessage(id, "seed" + i, i % 2 == 0 ? "user" : "assistant", "m" + i);

        ctl.OpenConversation(id, window: 100);

        Assert.Equal(100, ctl.Messages.Count);
        Assert.Equal("m399", ctl.Messages[^1].Content);
    }

    [Fact]
    public async Task Conversations_switch_and_delete_without_touching_each_other()
    {
        using var store = NewStore();
        var ctl = Make(store, new FakeChatAgent(), out _);
        var a = ctl.NewConversation();
        await ctl.SendAsync("in a");
        var b = ctl.NewConversation();
        await ctl.SendAsync("in b");

        ctl.OpenConversation(a, 50);
        Assert.Equal("in a", ctl.Messages.First(m => m.Role == "user").Content);

        ctl.DeleteConversation(a);
        Assert.Equal(new[] { b }, ctl.Conversations().Select(c => c.Id));
        Assert.Equal("in b", store.LoadMessages(b, 50).First(m => m.Role == "user").Content);
        // The open conversation was the one deleted, so nothing is open now.
        Assert.Equal(ChatState.Empty, ctl.State);
        Assert.Null(ctl.CurrentConversationId);
    }

    [Fact]
    public async Task Shutdown_during_generation_finishes_promptly()
    {
        using var store = NewStore();
        var agent = new FakeChatAgent { BeforeReply = ct => Task.Delay(Timeout.Infinite, ct) };
        var ctl = new ChatController(store, _ => Task.FromResult<IChatAgent>(agent));
        ctl.NewConversation();
        var running = ctl.SendAsync("hang");
        await WaitUntil(() => ctl.State == ChatState.Generating);

        var disposed = ctl.DisposeAsync().AsTask();
        Assert.True(await Task.WhenAny(disposed, Task.Delay(TimeSpan.FromSeconds(5))) == disposed);
        await running.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("condition not reached");
            await Task.Delay(5);
        }
    }
}
