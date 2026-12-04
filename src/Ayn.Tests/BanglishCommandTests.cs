using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Ayn.Agent;
using WindowsBuddy.Extras.AiModels;
using WindowsBuddy.Tools.Assistant;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Banglish (Bengali in Latin script) support for the deterministic paths shared by the Assistant chat
/// and the voice assistant. English and Bangla-script cases live in the original test files.
/// </summary>
public class BanglishNormalizerTests
{
    [Theory]
    [InlineData("whatsapp kholo", "open whatsapp")]
    [InlineData("pc lock koro", "lock the pc")]
    [InlineData("ekta note likho dudh kino", "write a note dudh kino")]
    [InlineData("note a amar nam likho", "write amar name on the note")]
    [InlineData("amar kalendar ki ace", "amar calendar ki ace")]
    [InlineData("break suru koro", "start a break")]
    [InlineData("namaz kholo", "open salat")]
    [InlineData("kalendar kholo", "open calendar")]
    public void CanonicalisesBanglishCommands(string text, string expected) =>
        Assert.Equal(expected, BanglishNormalizer.Normalize(text));

    [Fact]
    public void LeavesBanglaScriptAloneApartFromJoinersAndDanda()
    {
        Assert.Equal("কখ গ", BanglishNormalizer.Normalize("ক\u200Dখ।গ"));
        Assert.Equal("হোয়াটসঅ্যাপ খোলো", BanglishNormalizer.Normalize("হোয়াটসঅ্যাপ খোলো"));
    }

    [Fact]
    public void KeepsTheUsersOwnWordsInANote()
    {
        Assert.Equal("write a note amar government job", BanglishNormalizer.Normalize("note likho amar government job"));
    }

    [Fact]
    public void RoutingVariantAddsQuestionAndToolSynonyms()
    {
        Assert.Equal("my task what", BanglishNormalizer.NormalizeForRouting("amar kaj ki"));
        Assert.Equal("today email how", BanglishNormalizer.NormalizeForRouting("ajker email koto"));
        Assert.Equal("next salat when", BanglishNormalizer.NormalizeForRouting("porer namaz kobe"));
    }

    [Theory]
    [InlineData("whatsapp kholo", true)]
    [InlineData("আমার ইমেইল", false)]
    [InlineData("", false)]
    public void LooksLikeBanglish_DetectsLatinScript(string text, bool expected) =>
        Assert.Equal(expected, BanglishNormalizer.LooksLikeBanglish(text));
}

public class BanglishParserTests
{
    [Theory]
    [InlineData("whatsapp kholo", "whatsapp")]
    [InlineData("kholo youtube", "youtube")]
    [InlineData("chrome khulun", "chrome")]
    public void OpenApp_AcceptsBanglishVerbs(string text, string app)
    {
        var cmd = PcCommandParser.Parse(text);
        Assert.Equal(PcCommandKind.OpenApp, cmd.Kind);
        Assert.Equal(app, cmd.Target);
    }

    [Theory]
    [InlineData("pc lock koro", PcCommandKind.LockPc)]
    [InlineData("lock koro", PcCommandKind.LockPc)]
    [InlineData("settings kholo", PcCommandKind.OpenSettings)]
    [InlineData("task manager kholo", PcCommandKind.OpenTaskManager)]
    public void SystemActions_AcceptBanglish(string text, PcCommandKind kind) =>
        Assert.Equal(kind, PcCommandParser.Parse(text).Kind);

    [Theory]
    [InlineData("ekta note likho dudh kino", "dudh kino")]
    [InlineData("note likho call mum", "call mum")]
    [InlineData("note a amar nam likho", "amar name")]
    public void WriteNote_AcceptsBanglish(string text, string body)
    {
        var cmd = PcCommandParser.Parse(text);
        Assert.Equal(PcCommandKind.WriteNote, cmd.Kind);
        Assert.Equal(body, cmd.Body);
    }

    [Fact]
    public void ACalendarTabRequest_IsNotMisroutedAsAnApp()
    {
        Assert.Equal(PcCommandKind.None, PcCommandParser.Parse("kalendar kholo").Kind);
        Assert.Equal(PcCommandKind.None, PcCommandParser.Parse("mail kholo").Kind);
    }

    [Theory]
    [InlineData("amar kalendar ki ace", AssistantIntent.TodayEvents)]
    [InlineData("ajker email koto", AssistantIntent.UnreadMail)]
    [InlineData("amar kaj ki", AssistantIntent.OpenTasks)]
    [InlineData("kaj add dudh kino", AssistantIntent.AddTask)]
    [InlineData("porer namaz kobe", AssistantIntent.NextSalat)]
    [InlineData("abahaoa kemon", AssistantIntent.Weather)]
    [InlineData("screen time koto", AssistantIntent.ScreenTime)]
    [InlineData("ki koro", AssistantIntent.Chat)]
    [InlineData("what is an email?", AssistantIntent.Chat)]
    public void AssistantRouter_AcceptsBanglishWithoutBreakingEnglish(string text, AssistantIntent expected) =>
        Assert.Equal(expected, AssistantRouter.Route(text));

    [Fact]
    public void BanglishTaskTitle_KeepsTheUsersWords()
    {
        Assert.Equal(AssistantIntent.AddTask, AssistantRouter.Route("kaj add dudh kino"));
        Assert.Equal("dudh kino", AssistantRouter.TaskTitle("kaj add dudh kino"));
    }
}

/// <summary>The shared router: commands and tools are decided once, with fake PC actions and notes.</summary>
public class BanglishRoutingTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ayn-banglish-" + Guid.NewGuid().ToString("N"));
    private readonly UserMemoryStore _memory;
    private readonly FakePc _pc = new();
    private readonly FakeNotes _notes = new();

    public BanglishRoutingTests()
    {
        Directory.CreateDirectory(_folder);
        _memory = new UserMemoryStore(Path.Combine(_folder, "user-memory.json"));
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
    }

    private Task<string> RunAsync(string text) =>
        AssistantRequestRouter.TryRunAsync(text, _memory, _pc, _notes, CancellationToken.None);

    [Fact]
    public async Task BanglishOpenApp_OpensTheApp()
    {
        Assert.Contains("whatsapp", await RunAsync("whatsapp kholo"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new[] { "whatsapp" }, _pc.Opened);
    }

    [Fact]
    public async Task BanglishLock_LocksThePc()
    {
        await RunAsync("pc lock koro");
        Assert.Equal(new[] { "lock" }, _pc.SystemCalls);
    }

    [Fact]
    public async Task BanglishNote_SavesTheUsersWords()
    {
        await RunAsync("ekta note likho dudh kino");
        Assert.Equal(new[] { "dudh kino" }, _notes.Saved);
    }

    [Fact]
    public async Task BanglishNote_UsesTheSavedName()
    {
        _memory.Add("amar nam Selim");
        await RunAsync("note a amar nam likho");
        Assert.Equal(new[] { "Selim" }, _notes.Saved);
    }

    [Fact]
    public async Task BanglishMemory_SavesTheFactVerbatim()
    {
        var reply = await RunAsync("mone rekho ami short answer pasand kori");
        Assert.Contains("Saved to your memory", reply);
        Assert.Equal("ami short answer pasand kori", _memory.List().Single().Text);
        Assert.Empty(_notes.Saved);
    }

    [Fact]
    public async Task NonCommandBanglish_FallsThroughToTheChatModel()
    {
        Assert.Null(await RunAsync("ki koro?"));
        Assert.Empty(_pc.Opened);
        Assert.Empty(_notes.Saved);
    }

    private sealed class FakePc : IPcActions
    {
        public List<string> Opened { get; } = new();
        public List<string> SystemCalls { get; } = new();

        public Task<PcActionResult> OpenAppAsync(string name, CancellationToken ct)
        {
            Opened.Add(name);
            return Task.FromResult(new PcActionResult(true, "Opening " + name + "."));
        }

        public PcActionResult LockPc() { SystemCalls.Add("lock"); return new PcActionResult(true, "Done."); }
        public PcActionResult OpenSettings() { SystemCalls.Add("settings"); return new PcActionResult(true, "Done."); }
        public PcActionResult OpenTaskManager() { SystemCalls.Add("taskmanager"); return new PcActionResult(true, "Done."); }
        public Task<PcActionResult> CloseAppAsync(string name, CancellationToken ct) => Task.FromResult(new PcActionResult(true, "Closed " + name + "."));
    }

    private sealed class FakeNotes : INoteWriter
    {
        public List<string> Saved { get; } = new();
        public PcActionResult Create(string body) { Saved.Add(body); return new PcActionResult(true, "saved"); }
    }
}

/// <summary>UI invariants: the Assistant still owns its scrolling and now advertises Banglish input.</summary>
public class BanglishAssistantViewInvariantTests
{
    [Fact]
    public void AssistantView_OwnsItsScrollingAndOffersABanglishStarter()
    {
        RunSta(() =>
        {
            var tool = new AssistantTool();
            var view = Assert.IsType<Grid>(tool.CreateView());
            Assert.Equal("NoOuterScroll", view.Tag);

            var labels = Descendants(view).OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
            Assert.Contains(labels, t => t.Contains("Banglish", StringComparison.OrdinalIgnoreCase));

            // With no chat open the empty state is just a hint. Start one the way a user does, then check
            // the Banglish starter chip is offered.
            var newChat = Descendants(view).OfType<Border>()
                .First(b => b.Child is TextBlock t && t.Text.Contains("New chat", StringComparison.Ordinal));
            newChat.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            {
                RoutedEvent = UIElement.MouseLeftButtonUpEvent,
            });
            labels = Descendants(view).OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
            Assert.Contains(labels, t => t == "amar kalendar ki ace?");
        });
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is not DependencyObject item) continue;
            yield return item;
            foreach (var nested in Descendants(item)) yield return nested;
        }
    }

    private static void RunSta(Action action) => StaTestThread.Run(action);
}

/// <summary>State invariant: a command reply is persisted as one exchange and never starts the model.</summary>
public class BanglishChatStateInvariantTests
{
    [Fact]
    public async Task CommandReply_IsPersistedAsOneExchange_WithoutStartingTheAgent()
    {
        var path = Path.Combine(Path.GetTempPath(), "ayn-banglish-chat-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            using var store = new ChatStore(path);
            int agentStarts = 0;
            var chat = new ChatController(store, _ =>
            {
                agentStarts++;
                return Task.FromResult<IChatAgent>(new NeverCalledAgent());
            });

            chat.NewConversation();
            Assert.True(chat.RecordExchange("whatsapp kholo", "Opening WhatsApp."));

            Assert.Equal(0, agentStarts);
            Assert.Equal(2, chat.Messages.Count);
            Assert.Equal("user", chat.Messages[0].Role);
            Assert.Equal("assistant", chat.Messages[1].Role);
            Assert.Equal(ChatState.Ready, chat.State);
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    private sealed class NeverCalledAgent : IChatAgent
    {
        public Task<string> RunAsync(string conversationId, string text, Action<string> onToken,
            bool recordUserTurn, CancellationToken ct) =>
            throw new InvalidOperationException("A command must never reach the model.");
    }
}
