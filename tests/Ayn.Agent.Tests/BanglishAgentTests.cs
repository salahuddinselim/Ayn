using System.Runtime.CompilerServices;
using System.Text.Json;
using Ayn.Agent;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>
/// Banglish support at the agent layer: canonicalisation, memory commands and the prompt that
/// reaches llama-server through the inference provider.
/// </summary>
public sealed class BanglishAgentTests
{
    [Theory]
    [InlineData("whatsapp kholo", "open whatsapp")]
    [InlineData("amar nam likho", "amar name write")]
    [InlineData("pc lock koro", "lock the pc")]
    [InlineData("", "")]
    public void Normalize_IsSafePureLogic(string text, string expected) =>
        Assert.Equal(expected, BanglishNormalizer.Normalize(text));

    [Fact]
    public void BanglishMemory_RemembersAndForgets()
    {
        var path = Path.Combine(Path.GetTempPath(), "ayn-banglish-memory-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var store = new UserMemoryStore(path);
            Assert.True(UserMemoryIntent.TryHandle(store, "mone rekho ami short answer pasand", out var saved));
            Assert.Contains("Saved to your memory", saved);
            Assert.Equal("ami short answer pasand", Assert.Single(store.List()).Text);

            Assert.True(UserMemoryIntent.TryHandle(store, "bhul jao short answer", out var removed));
            Assert.Contains("Deleted from your memory", removed);
            Assert.Empty(store.List());
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    [Fact]
    public async Task ChatPrompt_TellsTheModelAboutBanglishAndKeepsTheUsersWording()
    {
        var llm = new CapturingLlm();
        var path = Path.Combine(Path.GetTempPath(), "ayn-banglish-prompt-" + Guid.NewGuid().ToString("N") + ".db");
        using var store = new AynSessionStore(path);
        var agent = new AynAgentService(llm, new AynToolRegistry(), store);

        var text = "amar kalendar ki ace?";
        await agent.RunAsync("s1", text);

        Assert.NotNull(llm.Messages);
        Assert.Equal("system", llm.Messages![0].Role);
        Assert.Contains("Banglish", llm.Messages[0].Content, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(text, llm.Messages[^1].Content);
        Assert.Equal("user", llm.Messages[^1].Role);
        try { File.Delete(path); } catch { }
    }

    private sealed class CapturingLlm : Ayn.Agent.Inference.IInferenceProvider
    {
        public IReadOnlyList<AynMessage>? Messages { get; private set; }

        public async IAsyncEnumerable<string> StreamChatAsync(IReadOnlyList<AynMessage> messages,
            Ayn.Agent.Inference.InferenceOptions options,
            [EnumeratorCancellation] CancellationToken ct)
        {
            Messages = messages;
            await Task.Yield();
            yield return "ok";
        }
    }
}
