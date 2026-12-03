using Ayn.Agent;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>A spoken question and its answer are saved to the chat, so they can be read there instead of in a popup.</summary>
public sealed class VoiceExchangeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "AynVoiceExchange", Guid.NewGuid().ToString("N"));

    public VoiceExchangeTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    [Fact]
    public void RecordExchange_SavesTheQuestionAndTheAnswer_InOrder()
    {
        using var store = new ChatStore(Path.Combine(_dir, "chat.db"));
        var controller = new ChatController(store, _ => Task.FromResult<IChatAgent>(new FakeChatAgent()));

        bool saved = controller.RecordExchange("what is on my calendar", "Nothing scheduled today.");

        Assert.True(saved);
        var messages = store.LoadMessages(controller.CurrentConversationId!, 50);
        Assert.Equal(2, messages.Count);
        Assert.Equal("user", messages[0].Role);
        Assert.Equal("what is on my calendar", messages[0].Content);
        Assert.Equal("assistant", messages[1].Role);
        Assert.Equal("Nothing scheduled today.", messages[1].Content);
    }
}
