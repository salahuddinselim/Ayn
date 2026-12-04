using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Ayn.Agent;
using WindowsBuddy.Core;

namespace WindowsBuddy.Extras.AiModels;

public enum PcCommandKind
{
    None,
    OpenApp,
    CloseApp,
    LockPc,
    OpenSettings,
    OpenTaskManager,
    WriteNote,
}

/// <summary>A PC or note command. Only the fields for its kind are set. Body is the note text, Target the app name.</summary>
public sealed record PcCommand(PcCommandKind Kind, string Target = "", string Body = "");

public sealed record PcActionResult(bool Ok, string Message);

/// <summary>Opens apps and does system actions. The Windows implementation is in <c>WindowsPcActions</c>; tests use a fake.</summary>
public interface IPcActions
{
    Task<PcActionResult> OpenAppAsync(string name, CancellationToken ct);
    PcActionResult LockPc();
    PcActionResult OpenSettings();
    PcActionResult OpenTaskManager();
    Task<PcActionResult> CloseAppAsync(string name, CancellationToken ct);
}

/// <summary>Saves a note. Returns only after the note is on disk, so a success reply is true.</summary>
public interface INoteWriter
{
    PcActionResult Create(string body);
}

/// <summary>
/// Turns a typed or spoken request into a PC or note command. English and Bangla phrases. Pure logic, unit-tested.
/// The text is normalised first: zero-width joiners are dropped (Bangla conjuncts often carry them), the Bengali
/// full stop "।" becomes a space, and case and spacing are folded.
/// </summary>
public static class PcCommandParser
{
    /// <summary>Words that name a dock tab or a built-in action. "open mail" is a tab, not an app.</summary>
    private static readonly HashSet<string> ReservedWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "salat", "prayer", "prayers", "mail", "email", "calendar", "break", "breaks", "water", "hydration",
        "system", "power", "home", "settings", "note", "notes", "task manager", "taskmanager",
    };

    /// <summary>Bangla app names and words mapped to the English name the app index knows.</summary>
    private static readonly Dictionary<string, string> BanglaAppNames = new(StringComparer.Ordinal)
    {
        ["হোয়াটসঅ্যাপ"] = "whatsapp",
        ["ইউটিউব"] = "youtube",
        ["ফেসবুক"] = "facebook",
        ["ক্রোম"] = "chrome",
        ["গুগল ক্রোম"] = "chrome",
        ["নোটপ্যাড"] = "notepad",
        ["ক্যালকুলেটর"] = "calculator",
        ["এক্সেল"] = "excel",
        ["ওয়ার্ড"] = "word",
        ["পাওয়ারপয়েন্ট"] = "powerpoint",
        ["স্পটিফাই"] = "spotify",
        ["টেলিগ্রাম"] = "telegram",
        ["জুম"] = "zoom",
        ["ভিএলসি"] = "vlc",
    };

    private static readonly Regex LockPc = new(
        @"^(?:please\s+)?(?:lock|lock\s+(?:the|my)?)\s*(?:the\s+|my\s+)?(?:pc|computer|screen|laptop|windows)$|^(?:পিসি|কম্পিউটার|স্ক্রিন|ল্যাপটপ)\s+লক\s*(?:করো|কর|করুন)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex TaskManager = new(
        @"^(?:please\s+)?(?:open|show|launch|start)\s+(?:the\s+)?task\s*manager$|^টাস্ক\s*ম্যানেজার\s*(?:খোলো|খুলো)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex Settings = new(
        @"^(?:please\s+)?(?:open|show)\s+(?:the\s+|windows\s+)?settings$|^(?:সেটিংস|সেটিং)\s+(?:খোলো|খুলো)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Notes. "write my name on the note", "add a note buy milk", "note: call mum", and the Bangla forms.
    private static readonly Regex NoteOnThe = new(
        @"^(?:please\s+)?(?:write|put|type|add)\s+(?<body>.+?)\s+(?:on|in|to)\s+(?:the\s+|a\s+|my\s+|an\s+|new\s+)*notes?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // "add to my note: buy milk", "write in my note that call mum", "put it on the note: hello".
    private static readonly Regex NoteToPrefix = new(
        @"^(?:please\s+)?(?:add|write|put|type|save)\s+(?:it\s+|this\s+|that\s+)?(?:to|in|on)\s+(?:my\s+|the\s+|a\s+)?notes?\s*(?::|-|that)?\s*(?<body>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex NoteAdd = new(
        @"^(?:please\s+)?(?:add|make|create|take|write|save)\s+(?:a\s+|an\s+|one\s+|new\s+)*notes?\s*(?:saying\s+|that\s+|with\s+|about\s+|:|-)?\s*(?<body>.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex NotePrefix = new(
        @"^note\s*(?::|-|that)\s*(?<body>.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex BanglaNoteOnThe = new(
        @"^(?:নোটে|নোটবুকে)\s+(?<body>.+?)\s+(?:লেখো|লিখো|লেখ|লিখ|লিখে\s+রাখো|লিখে\s+দাও)$|^(?<body>.+?)\s+(?:নোটে|নোটবুকে)\s+(?:লেখো|লিখো|লেখ|লিখ|লিখে\s+রাখো|লিখে\s+দাও)$",
        RegexOptions.CultureInvariant);

    private static readonly Regex BanglaNoteAdd = new(
        @"^(?:একটা\s+|একটি\s+)?নোট\s+(?:লেখো|লিখো|যোগ\s+করো|তৈরি\s+করো|বানাও)\s*(?<body>.*)$",
        RegexOptions.CultureInvariant);

    // Open an app. English: "open whatsapp", "launch the spotify app". Bangla: "হোয়াটসঅ্যাপ খোলো", "খোলো ইউটিউব".
    private static readonly Regex OpenEnglish = new(
        @"^(?:please\s+)?(?:open|launch|start|run)\s+(?:the\s+|my\s+)?(?<app>.+?)(?:\s+(?:app|application|program))?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Close an app: "close whatsapp", "quit chrome", "chrome bondho koro", "বন্ধ করো ক্রোম", "ক্রোম বন্ধ করো".
    private static readonly Regex CloseEnglish = new(
        @"^(?:please\s+)?(?:close|quit|exit|kill)\s+(?:the\s+|my\s+)?(?<app>.+?)(?:\s+(?:app|application|program|window))?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex CloseBanglishAfter = new(
        @"^(?<app>.+?)\s+(?:bondho|bondo)\s+(?:koro|kor|korun|koren)$|^(?<app>.+?)\s+(?:বন্ধ\s+করো|বন্ধ\s+কর|বন্ধ\s+করুন)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex CloseBanglishBefore = new(
        @"^(?:bondho|bondo)\s+(?:koro|kor|korun|koren)\s+(?<app>.+)$|^(?:বন্ধ\s+করো|বন্ধ\s+কর|বন্ধ\s+করুন)\s+(?<app>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex OpenBanglaAfter = new(
        @"^(?<app>.+?)\s+(?:খোলো|খুলো|চালু\s+করো|চালাও)$",
        RegexOptions.CultureInvariant);

    private static readonly Regex OpenBanglaBefore = new(
        @"^(?:খোলো|খুলো|চালু\s+করো|চালাও)\s+(?<app>.+)$",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// Lower-cases, drops zero-width joiners, turns "।" into a space, collapses spaces, and canonicalises
    /// Banglish command words ("kholo" → "open", "note likho …" → "write a note …") so the same rules
    /// handle English, Bangla script and Banglish. Non-command words are left alone.
    /// </summary>
    public static string Normalize(string text) => BanglishNormalizer.Normalize(text);

    public static PcCommand Parse(string text)
    {
        var s = Normalize(text);
        if (s.Length == 0) return new PcCommand(PcCommandKind.None);

        if (LockPc.IsMatch(s)) return new PcCommand(PcCommandKind.LockPc);
        if (TaskManager.IsMatch(s)) return new PcCommand(PcCommandKind.OpenTaskManager);
        if (Settings.IsMatch(s)) return new PcCommand(PcCommandKind.OpenSettings);

        var note = MatchNote(s);
        if (note is not null) return note;

        var close = MatchCloseApp(s);
        if (close is not null) return new PcCommand(PcCommandKind.CloseApp, Target: close);

        var app = MatchOpenApp(s);
        if (app is not null) return new PcCommand(PcCommandKind.OpenApp, Target: app);

        return new PcCommand(PcCommandKind.None);
    }

    /// <summary>The English app name for a Bangla or English request, e.g. "হোয়াটসঅ্যাপ" → "whatsapp".</summary>
    public static string AppNameFor(string name)
    {
        var key = Normalize(name);
        foreach (var pair in BanglaAppNames)
        {
            if (Normalize(pair.Key) == key) return pair.Value;
        }
        return key;
    }

    private static PcCommand MatchNote(string s)
    {
        Match m;
        if ((m = NoteOnThe.Match(s)).Success) return new PcCommand(PcCommandKind.WriteNote, Body: m.Groups["body"].Value.Trim());
        if ((m = BanglaNoteOnThe.Match(s)).Success) return new PcCommand(PcCommandKind.WriteNote, Body: m.Groups["body"].Value.Trim());
        if ((m = BanglaNoteAdd.Match(s)).Success) return new PcCommand(PcCommandKind.WriteNote, Body: m.Groups["body"].Value.Trim());
        if ((m = NotePrefix.Match(s)).Success) return new PcCommand(PcCommandKind.WriteNote, Body: m.Groups["body"].Value.Trim());
        if ((m = NoteToPrefix.Match(s)).Success) return new PcCommand(PcCommandKind.WriteNote, Body: m.Groups["body"].Value.Trim());
        if ((m = NoteAdd.Match(s)).Success) return new PcCommand(PcCommandKind.WriteNote, Body: m.Groups["body"].Value.Trim());
        return null;
    }

    private static string MatchCloseApp(string s)
    {
        string app = null;
        var m = CloseEnglish.Match(s);
        if (m.Success) app = m.Groups["app"].Value;
        else if ((m = CloseBanglishAfter.Match(s)).Success) app = m.Groups["app"].Value;
        else if ((m = CloseBanglishBefore.Match(s)).Success) app = m.Groups["app"].Value;
        if (app is null) return null;

        app = app.Trim();
        if (app.Length < 2 || ReservedWords.Contains(app)) return null;
        return AppNameFor(app);
    }

    private static string MatchOpenApp(string s)
    {
        string app = null;
        var m = OpenEnglish.Match(s);
        if (m.Success) app = m.Groups["app"].Value;
        else if ((m = OpenBanglaAfter.Match(s)).Success) app = m.Groups["app"].Value;
        else if ((m = OpenBanglaBefore.Match(s)).Success) app = m.Groups["app"].Value;
        if (app is null) return null;

        app = app.Trim();
        if (app.Length < 2 || ReservedWords.Contains(app)) return null;
        if (app.StartsWith("a break", StringComparison.OrdinalIgnoreCase)) return null;
        if (app.Contains("break", StringComparison.OrdinalIgnoreCase) && app.Length < 12) return null;
        return AppNameFor(app);
    }
}

/// <summary>
/// Runs a parsed PC or note command. Every failure becomes a clear reply, and every failure is also written to the
/// engine log, so a command never disappears silently.
/// </summary>
public static class AssistantCommands
{
    /// <summary>The name the user gave for "my name", from a saved "remember that my name is …" item, or null.</summary>
    public static string NameFrom(UserMemoryStore memory)
    {
        if (memory is null) return null;
        foreach (var item in memory.List())
        {
            var m = System.Text.RegularExpressions.Regex.Match(item.Text,
                @"^(?:(?:my|amar|amaar)\s+)?(?:name|nam)\s*(?:is|holo)?\s+(?<name>.+)$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups["name"].Value.Trim();
        }
        return null;
    }

    /// <summary>
    /// Handles one request. Returns the reply, or null when the text is an ordinary message for the chat model.
    /// Memory commands ("remember that …", "forget …") go first, then PC and note commands.
    /// </summary>
    public static async Task<string> TryRunAsync(string text, UserMemoryStore memory, IPcActions pc, INoteWriter notes, CancellationToken ct = default)
    {
        if (UserMemoryIntent.TryHandle(memory, text, out var memoryReply)) return memoryReply;

        var command = PcCommandParser.Parse(text);
        switch (command.Kind)
        {
            case PcCommandKind.None:
                return null;

            case PcCommandKind.LockPc:
                return Describe(pc.LockPc());

            case PcCommandKind.OpenSettings:
                return Describe(pc.OpenSettings());

            case PcCommandKind.OpenTaskManager:
                return Describe(pc.OpenTaskManager());

            case PcCommandKind.OpenApp:
                return Describe(await pc.OpenAppAsync(command.Target, ct));

            case PcCommandKind.CloseApp:
                return Describe(await pc.CloseAppAsync(command.Target, ct));

            case PcCommandKind.WriteNote:
                return WriteNote(command.Body, memory, notes);
        }
        return null;
    }

    private static string WriteNote(string body, UserMemoryStore memory, INoteWriter notes)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "What should the note say?";
        }

        var text = body;
        if (IsMyNamePhrase(body))
        {
            var name = NameFrom(memory);
            if (name is null)
            {
                TransactionLogger.Info("Note not written: no saved name. Asked the user to say their name.");
                return "I don't know your name yet, so I didn't write the note. Say \"remember that my name is …\" and ask again.";
            }
            text = name;
        }

        var result = notes.Create(text);
        if (!result.Ok)
        {
            TransactionLogger.Warn("Note not saved: " + result.Message);
            return "I couldn't save the note. " + result.Message;
        }
        return "Saved to your notes: " + text;
    }

    private static bool IsMyNamePhrase(string body)
    {
        var s = PcCommandParser.Normalize(body);
        return s is "my name" or "আমার নাম" or "amar nam" or "amaar nam" or "amar name" or "amaar name";
    }

    private static string Describe(PcActionResult result)
    {
        return result.Message;
    }
}
