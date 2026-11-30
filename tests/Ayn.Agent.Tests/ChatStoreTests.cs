using Ayn.Agent;
using Xunit;

namespace Ayn.Agent.Tests;

public sealed class ChatStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "AynChatTests", Guid.NewGuid().ToString("N"));
    private string DbPath => Path.Combine(_dir, "chat.db");

    public ChatStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    [Fact]
    public void New_conversation_has_a_default_title_and_appears_in_the_list()
    {
        using var store = new ChatStore(DbPath);

        var id = store.CreateConversation();

        var list = store.ListConversations();
        Assert.Single(list);
        Assert.Equal(id, list[0].Id);
        Assert.Equal("New chat", list[0].Title);
    }

    [Fact]
    public void Messages_keep_their_order_and_roles()
    {
        using var store = new ChatStore(DbPath);
        var conv = store.CreateConversation();

        store.AppendMessage(conv, "m1", "user", "hello");
        store.AppendMessage(conv, "m2", "assistant", "hi there");
        store.AppendMessage(conv, "m3", "user", "how are you");

        var messages = store.LoadMessages(conv, limit: 50);
        Assert.Equal(new[] { "hello", "hi there", "how are you" }, messages.Select(m => m.Content));
        Assert.Equal(new[] { "user", "assistant", "user" }, messages.Select(m => m.Role));
    }

    [Fact]
    public void Appending_the_same_message_id_twice_stores_one_message()
    {
        using var store = new ChatStore(DbPath);
        var conv = store.CreateConversation();

        store.AppendMessage(conv, "dup", "user", "send once");
        store.AppendMessage(conv, "dup", "user", "send once");

        Assert.Single(store.LoadMessages(conv, limit: 50));
    }

    [Fact]
    public void Long_conversations_load_only_the_newest_bounded_window_in_order()
    {
        using var store = new ChatStore(DbPath);
        var conv = store.CreateConversation();
        for (int i = 0; i < 300; i++)
            store.AppendMessage(conv, "m" + i, i % 2 == 0 ? "user" : "assistant", "message " + i);

        var window = store.LoadMessages(conv, limit: 40);

        Assert.Equal(40, window.Count);
        Assert.Equal("message 260", window[0].Content);
        Assert.Equal("message 299", window[^1].Content);
    }

    [Fact]
    public void Status_can_be_updated_for_failed_and_cancelled_replies()
    {
        using var store = new ChatStore(DbPath);
        var conv = store.CreateConversation();
        store.AppendMessage(conv, "a1", "assistant", "partial answ", status: "streaming");

        store.SetStatus("a1", "cancelled");

        Assert.Equal("cancelled", store.LoadMessages(conv, 10).Single().Status);
    }

    [Fact]
    public void Messages_survive_a_restart()
    {
        string conv;
        using (var first = new ChatStore(DbPath))
        {
            conv = first.CreateConversation();
            first.AppendMessage(conv, "m1", "user", "remember this");
            first.AppendMessage(conv, "m2", "assistant", "saved");
        }

        using var second = new ChatStore(DbPath);
        var messages = second.LoadMessages(conv, 50);

        Assert.Equal(new[] { "remember this", "saved" }, messages.Select(m => m.Content));
    }

    [Fact]
    public void Deleting_a_conversation_removes_only_its_messages()
    {
        using var store = new ChatStore(DbPath);
        var keep = store.CreateConversation();
        var drop = store.CreateConversation();
        store.AppendMessage(keep, "k1", "user", "keep me");
        store.AppendMessage(drop, "d1", "user", "delete me");

        store.DeleteConversation(drop);

        Assert.Equal(new[] { keep }, store.ListConversations().Select(c => c.Id));
        Assert.Empty(store.LoadMessages(drop, 50));
        Assert.Equal("keep me", store.LoadMessages(keep, 50).Single().Content);
    }

    [Fact]
    public void Deleting_a_conversation_after_restart_stays_deleted()
    {
        string conv;
        using (var first = new ChatStore(DbPath))
        {
            conv = first.CreateConversation();
            first.AppendMessage(conv, "m1", "user", "gone soon");
            first.DeleteConversation(conv);
        }

        using var second = new ChatStore(DbPath);
        Assert.Empty(second.ListConversations());
        Assert.Empty(second.LoadMessages(conv, 50));
    }

    [Fact]
    public void Empty_conversation_loads_as_empty()
    {
        using var store = new ChatStore(DbPath);
        var conv = store.CreateConversation();

        Assert.Empty(store.LoadMessages(conv, 50));
    }

    [Fact]
    public void Invalid_role_is_rejected_and_leaves_no_partial_row()
    {
        using var store = new ChatStore(DbPath);
        var conv = store.CreateConversation();

        Assert.ThrowsAny<Exception>(() => store.AppendMessage(conv, "bad", "system-admin", "x"));

        Assert.Empty(store.LoadMessages(conv, 50));
    }

    [Fact]
    public void Message_text_is_stored_literally_even_when_it_looks_like_sql()
    {
        using var store = new ChatStore(DbPath);
        var conv = store.CreateConversation();
        const string text = "'); DROP TABLE messages; --";

        store.AppendMessage(conv, "sql", "user", text);

        Assert.Equal(text, store.LoadMessages(conv, 10).Single().Content);
    }

    [Fact]
    public void Appending_to_an_unknown_conversation_is_rejected()
    {
        using var store = new ChatStore(DbPath);

        Assert.ThrowsAny<Exception>(() => store.AppendMessage("missing", "m1", "user", "orphan"));
    }
}
