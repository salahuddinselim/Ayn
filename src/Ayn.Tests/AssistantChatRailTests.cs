using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Ayn.Agent;
using WindowsBuddy.Tools.Assistant;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Chat rail in the Assistant view: creating a new chat, switching between chats, and keeping the chat list
/// and selection intact. The controller tests use a real SQLite file in a temp folder; no agent is started.
/// </summary>
public class AssistantChatRailTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ayn-chat-rail-" + Guid.NewGuid().ToString("N"));

    public AssistantChatRailTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private ChatController NewController(out ChatStore store)
    {
        store = new ChatStore(Path.Combine(_folder, "chat.db"));
        return new ChatController(store, _ => Task.FromException<IChatAgent>(new InvalidOperationException("no agent in tests")));
    }

    [Fact]
    public void NewChat_IsAddedToTheListAndBecomesTheSelection()
    {
        var chat = NewController(out var store);
        using var _ = store;

        var first = chat.NewConversation();
        var second = chat.NewConversation();

        Assert.Equal(second, chat.CurrentConversationId);
        Assert.Equal(ChatState.Ready, chat.State);
        Assert.Empty(chat.Messages);
        var ids = chat.Conversations().Select(c => c.Id).ToList();
        Assert.Contains(first, ids);
        Assert.Contains(second, ids);
    }

    [Fact]
    public void SwitchingBetweenChats_ShowsEachChatsOwnMessages()
    {
        var chat = NewController(out var store);
        using var _ = store;

        var a = chat.NewConversation();
        chat.RecordExchange("question for A", "answer for A");
        var b = chat.NewConversation();
        chat.RecordExchange("question for B", "answer for B");

        chat.OpenConversation(a);
        Assert.Equal(a, chat.CurrentConversationId);
        Assert.Contains(chat.Messages, m => m.Content == "question for A");
        Assert.DoesNotContain(chat.Messages, m => m.Content == "question for B");

        chat.OpenConversation(b);
        Assert.Equal(b, chat.CurrentConversationId);
        Assert.Contains(chat.Messages, m => m.Content == "question for B");
        Assert.DoesNotContain(chat.Messages, m => m.Content == "question for A");
    }

    [Fact]
    public void ManyChats_AllStayInTheList_SoTheRailCanScrollThroughThem()
    {
        var chat = NewController(out var store);
        using var _ = store;

        var created = Enumerable.Range(0, 60).Select(_ => chat.NewConversation()).ToList();

        var listed = chat.Conversations().Select(c => c.Id).ToHashSet();
        Assert.Equal(60, listed.Count);
        Assert.All(created, id => Assert.Contains(id, listed));
    }

    [Fact]
    public void DeletingTheOpenChat_ClearsTheSelection_AndKeepsOtherChats()
    {
        var chat = NewController(out var store);
        using var _ = store;

        var keep = chat.NewConversation();
        chat.RecordExchange("keep me", "ok");
        var drop = chat.NewConversation();
        chat.RecordExchange("drop me", "ok");

        chat.DeleteConversation(drop);
        Assert.Null(chat.CurrentConversationId);
        Assert.Equal(ChatState.Empty, chat.State);
        Assert.Contains(chat.Conversations(), c => c.Id == keep);
        Assert.DoesNotContain(chat.Conversations(), c => c.Id == drop);

        chat.OpenConversation(keep);
        Assert.Contains(chat.Messages, m => m.Content == "keep me");
    }

    [Fact]
    public void DeletingAnotherChat_KeepsTheCurrentSelection()
    {
        var chat = NewController(out var store);
        using var _ = store;

        var other = chat.NewConversation();
        chat.RecordExchange("other", "ok");
        var current = chat.NewConversation();
        chat.RecordExchange("current", "ok");

        chat.DeleteConversation(other);

        Assert.Equal(current, chat.CurrentConversationId);
        Assert.Contains(chat.Messages, m => m.Content == "current");
    }

    [Fact]
    public void AssistantView_KeepsItsOwnScrolling_SoTheChatRailIsNotScrolledAway()
    {
        RunSta(() =>
        {
            var tool = new AssistantTool();
            var view = Assert.IsType<Grid>(tool.CreateView());

            // The notch wraps views in an outer scroller unless they manage their own scrolling. The Assistant does
            // (the chat list and the thread each have a ScrollViewer), so the outer one would move New chat off screen.
            Assert.Equal("NoOuterScroll", view.Tag);

            // Column 0 is the chat rail; it holds the New chat button and the chat list.
            var rail = Assert.IsType<DockPanel>(view.Children.Cast<UIElement>().First(e => Grid.GetColumn(e) == 0));
            Assert.Contains(rail.Children.OfType<Border>(), b => b.Child is TextBlock t && t.Text.Contains("New chat"));
            Assert.NotEmpty(rail.Children.OfType<ScrollViewer>()); // the chat list scrolls on its own
        });
    }

    private static void RunSta(Action action) => StaTestThread.Run(action);
}
