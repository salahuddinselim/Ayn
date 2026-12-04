using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ayn.Agent;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>Parsing of PC-control and note commands, English and Bangla.</summary>
public class PcCommandParserTests
{
    [Theory]
    [InlineData("open whatsapp", "whatsapp")]
    [InlineData("Open WhatsApp", "whatsapp")]
    [InlineData("please launch the spotify app", "spotify")]
    [InlineData("start notepad", "notepad")]
    [InlineData("run microsoft word", "microsoft word")]
    public void OpenApp_ReadsTheAppName(string text, string app)
    {
        var cmd = PcCommandParser.Parse(text);
        Assert.Equal(PcCommandKind.OpenApp, cmd.Kind);
        Assert.Equal(app, cmd.Target);
    }

    [Theory]
    [InlineData("হোয়াটসঅ্যাপ খোলো", "whatsapp")]
    [InlineData("খোলো ইউটিউব", "youtube")]
    [InlineData("ক্রোম খুলো", "chrome")]
    [InlineData("গুগল ক্রোম চালু করো", "chrome")]
    public void OpenApp_AcceptsBanglaNamesAndVerbs(string text, string app)
    {
        var cmd = PcCommandParser.Parse(text);
        Assert.Equal(PcCommandKind.OpenApp, cmd.Kind);
        Assert.Equal(app, cmd.Target);
    }

    [Fact]
    public void OpenApp_IgnoresZeroWidthJoinersInBanglaNames()
    {
        // Bangla conjuncts can carry a zero-width joiner; it must not stop the name matching.
        var withJoiner = "হোয়াটস\u200Cঅ্যাপ খোলো";
        Assert.Equal("whatsapp", PcCommandParser.Parse(withJoiner).Target);
    }

    [Theory]
    [InlineData("open mail")]
    [InlineData("open calendar")]
    [InlineData("open salat")]
    [InlineData("open breaks")]
    [InlineData("start a break")]
    [InlineData("open water")]
    [InlineData("open notes")]
    public void OpenApp_DoesNotTakeDockTabsOrBuiltInWords(string text)
    {
        Assert.NotEqual(PcCommandKind.OpenApp, PcCommandParser.Parse(text).Kind);
    }

    [Theory]
    [InlineData("lock the pc", PcCommandKind.LockPc)]
    [InlineData("lock my computer", PcCommandKind.LockPc)]
    [InlineData("পিসি লক করো", PcCommandKind.LockPc)]
    [InlineData("open settings", PcCommandKind.OpenSettings)]
    [InlineData("সেটিংস খোলো", PcCommandKind.OpenSettings)]
    [InlineData("open task manager", PcCommandKind.OpenTaskManager)]
    public void SystemActions_AreRecognised(string text, PcCommandKind kind)
    {
        Assert.Equal(kind, PcCommandParser.Parse(text).Kind);
    }

    [Theory]
    [InlineData("write my name on the note", "my name")]
    [InlineData("write hello world on the notes", "hello world")]
    [InlineData("add a note buy milk", "buy milk")]
    [InlineData("add a note saying call mum", "call mum")]
    [InlineData("note: pay the bill", "pay the bill")]
    [InlineData("make a new note meeting at 5", "meeting at 5")]
    [InlineData("add to my note: buy milk", "buy milk")]
    [InlineData("write in my note that call mum", "call mum")]
    [InlineData("put it on the note: hello world", "hello world")]
    public void WriteNote_ReadsTheNoteText(string text, string body)
    {
        var cmd = PcCommandParser.Parse(text);
        Assert.Equal(PcCommandKind.WriteNote, cmd.Kind);
        Assert.Equal(body, cmd.Body);
    }

    [Theory]
    [InlineData("নোটে আমার নাম লেখো", "আমার নাম")]
    [InlineData("আমার নাম নোটে লেখো", "আমার নাম")]
    [InlineData("একটা নোট লেখো দুধ কিনো", "দুধ কিনো")]
    public void WriteNote_AcceptsBangla(string text, string body)
    {
        var cmd = PcCommandParser.Parse(text);
        Assert.Equal(PcCommandKind.WriteNote, cmd.Kind);
        Assert.Equal(body, cmd.Body);
    }

    [Theory]
    [InlineData("what is the capital of France?")]
    [InlineData("how do I make tea")]
    [InlineData("")]
    public void OrdinaryMessages_AreNotCommands(string text)
    {
        Assert.Equal(PcCommandKind.None, PcCommandParser.Parse(text).Kind);
    }

    [Fact]
    public void Normalize_DropsJoinersAndTheBengaliFullStop()
    {
        Assert.Equal("কখ গ", PcCommandParser.Normalize("ক\u200Dখ।গ"));
    }
}

public class AppMatcherTests
{
    private static readonly AppEntry[] Apps =
    {
        new("WhatsApp", "5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App", true),
        new("WordPad", @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\WordPad.lnk", false),
        new("Microsoft Word", @"C:\Start\Word.lnk", false),
        new("Notepad", @"C:\Start\Notepad.lnk", false),
        new("Google Chrome", @"C:\Start\Chrome.lnk", false),
    };

    [Fact]
    public void ExactName_WinsOverPartialMatches()
    {
        Assert.Equal("WhatsApp", AppMatcher.Find("whatsapp", Apps)!.Name);
    }

    [Fact]
    public void Prefix_Matches()
    {
        Assert.Equal("Notepad", AppMatcher.Find("note", Apps)!.Name);
    }

    [Fact]
    public void WordInsideAName_Matches()
    {
        Assert.Equal("Google Chrome", AppMatcher.Find("chrome", Apps)!.Name);
    }

    [Fact]
    public void SpacesAndCaseDoNotMatter()
    {
        Assert.Equal("Microsoft Word", AppMatcher.Find("MICROSOFT word", Apps)!.Name);
    }

    [Fact]
    public void AnUnknownApp_IsNotInvented()
    {
        Assert.Null(AppMatcher.Find("telegram", Apps));
    }

    [Fact]
    public void AVeryShortQuery_DoesNotMatchInsideNames()
    {
        Assert.Null(AppMatcher.Find("w", Apps));
    }
}

/// <summary>The command dispatcher with fake PC actions and a fake note writer.</summary>
public class AssistantCommandTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ayn-commands-" + Guid.NewGuid().ToString("N"));
    private readonly UserMemoryStore _memory;
    private readonly FakePc _pc = new();
    private readonly FakeNotes _notes = new();

    public AssistantCommandTests()
    {
        Directory.CreateDirectory(_folder);
        _memory = new UserMemoryStore(Path.Combine(_folder, "user-memory.json"));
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

    private Task<string> RunAsync(string text) =>
        AssistantCommands.TryRunAsync(text, _memory, _pc, _notes, CancellationToken.None);

    [Fact]
    public async Task OpenWhatsapp_CallsThePcAndReturnsItsMessage()
    {
        var reply = await RunAsync("open whatsapp");

        Assert.Equal(new[] { "whatsapp" }, _pc.Opened);
        Assert.Equal("Opening WhatsApp.", reply);
    }

    [Fact]
    public async Task OpenAnUnknownApp_ReturnsAClearNotFoundMessage()
    {
        _pc.NotFound = true;

        var reply = await RunAsync("open telegram");

        Assert.Contains("couldn't find", reply);
        Assert.Contains("telegram", reply);
    }

    [Fact]
    public async Task LockAndSettingsAndTaskManager_AreCalled()
    {
        await RunAsync("lock the pc");
        await RunAsync("open settings");
        await RunAsync("open task manager");

        Assert.Equal(new[] { "lock", "settings", "taskmanager" }, _pc.SystemCalls);
    }

    [Fact]
    public async Task WriteMyName_SavesTheSavedNameToTheNotes()
    {
        _memory.Add("my name is Selim");

        var reply = await RunAsync("write my name on the note");

        Assert.Equal(new[] { "Selim" }, _notes.Saved);
        Assert.Equal("Saved to your notes: Selim", reply);
    }

    [Fact]
    public async Task WriteMyName_WithoutASavedName_WritesNothingAndSaysWhy()
    {
        var reply = await RunAsync("write my name on the note");

        Assert.Empty(_notes.Saved);
        Assert.DoesNotContain("Saved", reply);
        Assert.Contains("name", reply);
    }

    [Fact]
    public async Task AddANote_SavesTheText()
    {
        var reply = await RunAsync("add a note buy milk");

        Assert.Equal(new[] { "buy milk" }, _notes.Saved);
        Assert.StartsWith("Saved to your notes", reply);
    }

    [Fact]
    public async Task AFailedSave_IsReportedAsAFailure_NotAsSuccess()
    {
        _notes.Fail = true;

        var reply = await RunAsync("add a note buy milk");

        Assert.StartsWith("I couldn't save the note", reply);
        Assert.DoesNotContain("Saved to your notes", reply);
    }

    [Fact]
    public async Task EmptyNote_AsksForTheText()
    {
        var reply = await RunAsync("write a note");

        Assert.Empty(_notes.Saved);
        Assert.Equal("What should the note say?", reply);
    }

    [Fact]
    public async Task RememberCommand_IsSavedAsMemory_NotAsANote()
    {
        var reply = await RunAsync("remember that I prefer short answers");

        Assert.Empty(_notes.Saved);
        Assert.Equal("I prefer short answers", _memory.List().Single().Text);
        Assert.Contains("Saved to your memory", reply);
    }

    [Fact]
    public async Task AnOrdinaryQuestion_IsLeftForTheChatModel()
    {
        Assert.Null(await RunAsync("what is the capital of France?"));
        Assert.Empty(_pc.Opened);
        Assert.Empty(_notes.Saved);
    }

    [Fact]
    public async Task BanglaNoteCommand_SavesTheNote()
    {
        var reply = await RunAsync("একটা নোট লেখো দুধ কিনো");

        Assert.Equal(new[] { "দুধ কিনো" }, _notes.Saved);
        Assert.StartsWith("Saved to your notes", reply);
    }

    private sealed class FakePc : IPcActions
    {
        public List<string> Opened { get; } = new();
        public List<string> SystemCalls { get; } = new();
        public bool NotFound { get; set; }

        public Task<PcActionResult> OpenAppAsync(string name, CancellationToken ct)
        {
            if (NotFound) return Task.FromResult(new PcActionResult(false, "I couldn't find an app called \"" + name + "\" on this PC."));
            Opened.Add(name);
            return Task.FromResult(new PcActionResult(true, "Opening WhatsApp."));
        }

        public PcActionResult LockPc() { SystemCalls.Add("lock"); return new PcActionResult(true, "Done."); }
        public PcActionResult OpenSettings() { SystemCalls.Add("settings"); return new PcActionResult(true, "Done."); }
        public PcActionResult OpenTaskManager() { SystemCalls.Add("taskmanager"); return new PcActionResult(true, "Done."); }

        public List<string> Closed { get; } = new();

        public Task<PcActionResult> CloseAppAsync(string name, CancellationToken ct)
        {
            Closed.Add(name);
            return Task.FromResult(new PcActionResult(true, "Closed " + name + "."));
        }
    }

    private sealed class FakeNotes : INoteWriter
    {
        public List<string> Saved { get; } = new();
        public bool Fail { get; set; }

        public PcActionResult Create(string body)
        {
            if (Fail) return new PcActionResult(false, "The disk is full.");
            Saved.Add(body);
            return new PcActionResult(true, "saved");
        }
    }
}

/// <summary>Speech diagnostics and the order in which Windows recognizers are tried (Bangla included).</summary>
public class SpeechDiagnosticsTests
{
    private static byte[] Pcm(params short[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    [Fact]
    public void Measure_ReturnsLengthAndPeak()
    {
        var pcm = Pcm(new short[16000]);
        var (seconds, peak, _) = SpeechDiagnostics.Measure(pcm);
        Assert.Equal(1.0, seconds, 3);
        Assert.Equal(0.0, peak);
    }

    [Fact]
    public void Describe_FlagsSilentAudio()
    {
        var text = SpeechDiagnostics.Describe(Pcm(new short[32000]));
        Assert.Contains("silent", text);
    }

    [Fact]
    public void Describe_DoesNotFlagAudibleSpeech()
    {
        var samples = Enumerable.Range(0, 16000).Select(i => (short)(i % 2 == 0 ? 8000 : -8000)).ToArray();
        Assert.DoesNotContain("silent", SpeechDiagnostics.Describe(Pcm(samples)));
    }

    [Fact]
    public void RecognizerOrder_UiLanguageFirst()
    {
        var order = SpeechDiagnostics.RecognizerOrder("en-US", new[] { "fr-FR", "en-US", "bn-BD" });
        Assert.Equal(new[] { "en-US", "bn-BD", "fr-FR" }, order);
    }

    [Fact]
    public void RecognizerOrder_TriesBanglaEvenWhenWindowsIsInEnglish()
    {
        var order = SpeechDiagnostics.RecognizerOrder("en-GB", new[] { "en-US", "bn-BD" });
        Assert.Equal("en-US", order[0]);
        Assert.Equal("bn-BD", order[1]);
    }

    [Fact]
    public void RecognizerOrder_OnlyBangla_IsStillUsed()
    {
        Assert.Equal(new[] { "bn-BD" }, SpeechDiagnostics.RecognizerOrder("en-US", new[] { "bn-BD" }));
    }

    [Fact]
    public void RecognizerOrder_NoRecognizers_IsEmpty()
    {
        Assert.Empty(SpeechDiagnostics.RecognizerOrder("en-US", Array.Empty<string>()));
    }
}

/// <summary>"close <app>" parsing in English, Banglish and Bangla.</summary>
public class CloseAppParserTests
{
    [Theory]
    [InlineData("close whatsapp", "whatsapp")]
    [InlineData("quit chrome", "chrome")]
    [InlineData("please close the spotify app", "spotify")]
    [InlineData("exit notepad", "notepad")]
    [InlineData("kill telegram", "telegram")]
    [InlineData("whatsapp bondho koro", "whatsapp")]
    [InlineData("bondho koro chrome", "chrome")]
    [InlineData("ক্রোম বন্ধ করো", "chrome")]
    [InlineData("বন্ধ করো হোয়াটসঅ্যাপ", "whatsapp")]
    public void CloseCommand_ReadsTheAppName(string text, string app)
    {
        var cmd = PcCommandParser.Parse(text);
        Assert.Equal(PcCommandKind.CloseApp, cmd.Kind);
        Assert.Equal(app, cmd.Target);
    }

    [Theory]
    [InlineData("close the break")]
    [InlineData("close water")]
    [InlineData("close mail")]
    public void CloseCommand_DoesNotTakeBuiltInWords(string text)
    {
        Assert.NotEqual(PcCommandKind.CloseApp, PcCommandParser.Parse(text).Kind);
    }

    [Fact]
    public void OpenStillWorks_AfterCloseWasAdded()
    {
        Assert.Equal(PcCommandKind.OpenApp, PcCommandParser.Parse("open whatsapp").Kind);
    }
}

/// <summary>Which running process a close request means, and when it is refused.</summary>
public class CloseAppPlannerTests
{
    private static RunningApp P(int pid, string name, bool window = true) => new(pid, name, window);

    [Fact]
    public void ARunningWindowedApp_IsClosed()
    {
        var plan = CloseAppPlanner.Plan("chrome", new[] { P(10, "chrome"), P(11, "notepad") });
        Assert.Equal(CloseOutcome.Close, plan.Outcome);
        Assert.Equal(10, plan.App.Pid);
    }

    [Fact]
    public void AnAppThatIsNotRunning_SaysSo()
    {
        var plan = CloseAppPlanner.Plan("telegram", new[] { P(10, "chrome") });
        Assert.Equal(CloseOutcome.NotRunning, plan.Outcome);
        Assert.Contains("not running", plan.Message);
    }

    [Fact]
    public void WindowsShell_IsNeverClosed()
    {
        var plan = CloseAppPlanner.Plan("explorer", new[] { P(4, "explorer") });
        Assert.Equal(CloseOutcome.Protected, plan.Outcome);
    }

    [Fact]
    public void Ayn_IsNeverClosed()
    {
        var plan = CloseAppPlanner.Plan("ayn", new[] { P(5, "Ayn") });
        Assert.Equal(CloseOutcome.Protected, plan.Outcome);
    }

    [Fact]
    public void ABackgroundProcessWithoutAWindow_IsReported_NotKilled()
    {
        var plan = CloseAppPlanner.Plan("spotify", new[] { P(7, "Spotify", window: false) });
        Assert.Equal(CloseOutcome.NoWindow, plan.Outcome);
        Assert.Contains("no window", plan.Message);
    }

    [Fact]
    public void AnEmptyRequest_AsksForAName()
    {
        var plan = CloseAppPlanner.Plan("  ", new[] { P(10, "chrome") });
        Assert.Equal(CloseOutcome.NotRunning, plan.Outcome);
        Assert.Contains("Say the name", plan.Message);
    }

    [Fact]
    public async Task ThroughTheDispatcher_CloseCommandReachesThePcActions()
    {
        var pc = new FakePcForClose();
        var reply = await AssistantCommands.TryRunAsync("close chrome", null, pc, new NoNotes(), CancellationToken.None);
        Assert.Equal(new[] { "chrome" }, pc.Closed);
        Assert.Equal("Closed chrome.", reply);
    }

    private sealed class FakePcForClose : IPcActions
    {
        public List<string> Closed { get; } = new();
        public Task<PcActionResult> OpenAppAsync(string name, CancellationToken ct) => Task.FromResult(new PcActionResult(true, "x"));
        public PcActionResult LockPc() => new(true, "x");
        public PcActionResult OpenSettings() => new(true, "x");
        public PcActionResult OpenTaskManager() => new(true, "x");
        public Task<PcActionResult> CloseAppAsync(string name, CancellationToken ct)
        {
            Closed.Add(name);
            return Task.FromResult(new PcActionResult(true, "Closed " + name + "."));
        }
    }

    private sealed class NoNotes : INoteWriter
    {
        public PcActionResult Create(string body) => new(true, "saved");
    }
}
