using System.Runtime.CompilerServices;
using Ayn.Agent;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>Scripted model: emits chunks, and can fail or hang after the first chunk.</summary>
public sealed class ScriptedLlm : Ayn.Agent.Inference.IInferenceProvider
{
    public enum Mode { Normal, FailAfterFirstChunk, HangAfterFirstChunk }

    private readonly Mode _mode;
    private readonly string[] _chunks;
    private int _calls;
    public int Calls => _calls;

    public ScriptedLlm(Mode mode, params string[] chunks)
    {
        _mode = mode;
        _chunks = chunks.Length > 0 ? chunks : new[] { "ok" };
    }

    public async IAsyncEnumerable<string> StreamChatAsync(IReadOnlyList<AynMessage> messages, Ayn.Agent.Inference.InferenceOptions options,
        [EnumeratorCancellation] CancellationToken ct)
    {
        int call = Interlocked.Increment(ref _calls);
        yield return _chunks[0];
        if (_mode == Mode.FailAfterFirstChunk && call == 1)
            throw new InvalidOperationException("model stopped unexpectedly");
        if (_mode == Mode.HangAfterFirstChunk && call == 1)
            await Task.Delay(Timeout.Infinite, ct);
        for (int i = 1; i < _chunks.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            yield return _chunks[i];
            await Task.Yield();
        }
    }
}

public sealed class AynAgentStreamingTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "AynStream_" + Guid.NewGuid().ToString("N") + ".db");
    private readonly AynSessionStore _store;

    public AynAgentStreamingTests() => _store = new AynSessionStore(_path);

    public void Dispose()
    {
        _store.Dispose();
        try { File.Delete(_path); } catch { }
    }

    [Fact]
    public async Task Tokens_are_reported_in_order_as_they_arrive()
    {
        var agent = new AynAgentService(new ScriptedLlm(ScriptedLlm.Mode.Normal, "Hel", "lo ", "there"),
            new AynToolRegistry(), _store);
        var seen = new List<string>();

        var result = await agent.RunAsync("s", "hi", onToken: seen.Add);

        Assert.Equal(new[] { "Hel", "lo ", "there" }, seen);
        Assert.Equal("Hello there", result.Text);
    }

    [Fact]
    public async Task Cancelled_reply_keeps_the_partial_text_and_marks_it_interrupted()
    {
        var agent = new AynAgentService(new ScriptedLlm(ScriptedLlm.Mode.HangAfterFirstChunk, "partial"),
            new AynToolRegistry(), _store);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            agent.RunAsync("s", "question", ct: cts.Token));

        var turns = _store.Recent("s");
        Assert.Equal(new[] { "user", "assistant" }, turns.Select(t => t.Role));
        Assert.Contains("partial", turns[1].Content);
        Assert.Contains("[interrupted]", turns[1].Content);
    }

    [Fact]
    public async Task Failed_reply_propagates_the_error_and_keeps_partial_text()
    {
        var agent = new AynAgentService(new ScriptedLlm(ScriptedLlm.Mode.FailAfterFirstChunk, "half"),
            new AynToolRegistry(), _store);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => agent.RunAsync("s", "question"));
        Assert.Equal("model stopped unexpectedly", ex.Message);

        var turns = _store.Recent("s");
        Assert.Equal(new[] { "user", "assistant" }, turns.Select(t => t.Role));
        Assert.Contains("[interrupted]", turns[1].Content);
    }

    [Fact]
    public async Task Retry_does_not_store_the_user_turn_twice()
    {
        var llm = new ScriptedLlm(ScriptedLlm.Mode.FailAfterFirstChunk, "first try", " more");
        var agent = new AynAgentService(llm, new AynToolRegistry(), _store);

        await Assert.ThrowsAsync<InvalidOperationException>(() => agent.RunAsync("s", "one question"));
        var retry = await agent.RunAsync("s", "one question", recordUserTurn: false);

        Assert.Equal("first try more", retry.Text);
        var userTurns = _store.Recent("s", count: 50).Where(t => t.Role == "user").ToList();
        Assert.Single(userTurns);
        Assert.Equal("one question", userTurns[0].Content);
    }

    [Fact]
    public async Task Normal_turns_are_still_recorded_once()
    {
        var agent = new AynAgentService(new ScriptedLlm(ScriptedLlm.Mode.Normal, "answer"),
            new AynToolRegistry(), _store);

        await agent.RunAsync("s", "question");

        var turns = _store.Recent("s");
        Assert.Equal(new[] { "user", "assistant" }, turns.Select(t => t.Role));
        Assert.Equal("answer", turns[1].Content);
    }
}
