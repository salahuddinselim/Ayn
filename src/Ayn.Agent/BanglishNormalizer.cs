using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Ayn.Agent;

/// <summary>
/// Canonicalises Banglish (Bengali written in Latin script) into the English keywords the deterministic
/// command parsers already understand. Bangla-script text is left as it is, apart from folding joiners,
/// the Bengali full stop and whitespace, so existing English and Bangla commands keep working unchanged.
///
/// Only command words are rewritten: the user's own words (a note body, a question, an app name) survive,
/// so a note written in Banglish is still saved in Banglish. The routing variant adds a small set of
/// question and tool synonyms used by the assistant's intent router.
/// Pure logic: no UI, no disk, no model calls.
/// </summary>
public static class BanglishNormalizer
{
    private const RegexOptions Options = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

    // Whole-command rewrites. Order matters: a more specific phrase must run before a broader one.
    private static readonly (string Pattern, string Replacement)[] CommandPhrases =
    {
        // Memory commands.
        (@"\b(?:mone\s+rekho|monay\s+rekho|mone\s+rakhe)\b", "remember that"),
        (@"\b(?:bhule?\s+jao|bhul\s+jadi|mone\s+theke\s+bad\s+deo)\b", "forget"),

        // Add a task: "kaj add dudh" / "add kaj dudh" -> "add task dudh".
        (@"\b(?:add|new)\s+kaj\b", "add task"),
        (@"\bkaj\s+add\b", "add task"),

        // "chalu koro whatsapp", "whatsapp chalao" -> "open whatsapp".
        (@"\b(?:chalu\s+koro|start\s+koro|run\s+koro|chalao|chalawo|chalaw)\b", "open"),

        // Lock the PC: "pc lock koro", "lock koro".
        (@"\b(?:pc|computer|screen|laptop|windows)\s+(?:lock|lak)\s*(?:koro|korun|karun|kore|de)?\b", "lock the pc"),
        (@"^(?:lock|lak)\s*(?:koro|korun|karun)?$", "lock the pc"),

        // Notes: "ekta note likho dudh kino" -> "write a note dudh kino".
        (@"^(?:(?:ekta|ekti|a|one|new|please)\s+)?(?:note|nota|noot|notebook|note\s*book)\s*(?:-e|te|e|a|er)?\s*(?:likho|lekh|likhe|likh|lekkho|write|add|koro|banao)\s+", "write a note "),
        // "note a amar nam likho" -> "write amar nam on the note".
        (@"^(?:(?:ekta|ekti|a)\s+)?(?:note|nota|noot)\s*(?:-e|te|e|a)?\s+(?<body>.+?)\s+(?:likho|lekh|likhe|likh|lekkho|write|add)\s*$", "write ${body} on the note"),

        // Built-in dock tabs and system pages: "settings kholo" -> "open settings".
        (@"^(?<name>settings|setting|task\s*manager|taskmanager|salat|namaz|namaj|prayer|prayers|mail|email|inbox|calendar|breaks?|water|hydration|system|power|home)\s+(?:kholo|khulun|khul|dekhao|dakhau|open|show)\s*$", "open ${name}"),

        // Hydration: "ek glass pani" -> "a glass of water", "pani log koro" -> "log water".
        (@"\b(?:ek\s+)?glass\s*(?:of\s*)?(?:pani|jol)\b", "drank a glass of water"),
        (@"\bek\s+glass\s*(?:of\s*)?water\b", "drank a glass of water"),
        (@"\b(?:log|add|drink|drank|had)\s+(?:pani|jol|water)\b", "log water"),
        (@"^(?:pani|jol|water)\s+(?<n>\d{2,4})\s*ml\b", "drank ${n} ml"),

        // Breaks: "break suru koro", "break skip koro".
        (@"\bbreak\s+(?<n>\d{1,3})\s*(?:minit|minutes?|mins?)\s*(?:er\s+)?(?:suru|shuru|start)\s+koro\b", "start a break for ${n} minutes"),
        (@"\bbreak\s+(?:suru|shuru|start)\s+koro\b", "start a break"),
        (@"\b(?:break\s+skip\s+koro|break\s+chodo|break\s+skip)\b", "skip the break"),

        // Common English phrasings with a Banglish tail.
        (@"\b(?:open|show|launch|start)\s+(?:koro|korun|karun)\b", "open"),
    };

    // Single command words, applied on token boundaries after the phrase rewrites.
    private static readonly (string Word, string Replacement)[] CommandWords =
    {
        ("kholo", "open"), ("khulun", "open"), ("khul", "open"), ("khol", "open"),
        ("dekhao", "show"), ("dakhau", "show"), ("chalu", "start"),
        ("nam", "name"), ("namta", "name"), ("namaz", "salat"), ("namaj", "salat"),
        ("kalendar", "calendar"), ("kelendar", "calendar"), ("kalindar", "calendar"),
        ("nota", "note"), ("noot", "note"), ("notebook", "note"),
        ("likho", "write"), ("likhe", "write"), ("likh", "write"), ("lekh", "write"), ("lekkho", "write"),
        ("pani", "water"), ("jol", "water"),
        ("kajgulo", "tasks"), ("taskgulo", "tasks"),
    };

    // Applied after the word map, for spellings that only become dock-tab names after mapping.
    private static readonly (string Pattern, string Replacement)[] FinalPhrases =
    {
        (@"^(?<name>settings|setting|task\s*manager|taskmanager|salat|prayer|prayers|mail|email|inbox|calendar|breaks?|water|hydration|system|power|home)\s+(?:open|show)\s*$", "open ${name}"),
        // "whatsapp kholo" becomes "whatsapp open"; the English parsers expect the verb first.
        (@"^(?<app>.+)\s+open$", "open ${app}"),
        (@"^(?:pani|water)\s+(?:log|add)\s*(?:koro)?$", "log water"),
    };

    // Extra synonyms for tool routing only. They never touch a note body or an app name.
    private static readonly (string Word, string Replacement)[] RoutingWords =
    {
        // Personal and time cues: only the router needs them; notes keep the user's own words.
        ("amar", "my"), ("amaar", "my"), ("amake", "me"), ("amader", "our"),
        ("ajke", "today"), ("ajker", "today"), ("aaj", "today"), ("aajker", "today"),
        ("kalke", "tomorrow"), ("porer", "next"),
        ("ki", "what"), ("keno", "why"), ("kobe", "when"), ("kothay", "where"),
        ("kivabe", "how"), ("kemon", "how"), ("koto", "how"),
        ("kaj", "task"),
        ("imel", "email"), ("imail", "email"), ("imeil", "email"),
        ("kalendar", "calendar"), ("kelendar", "calendar"), ("kalindar", "calendar"),
        ("miting", "meeting"), ("shejule", "schedule"),
        ("abahaoa", "weather"), ("abahawa", "weather"), ("abaohawa", "weather"), ("abaoa", "weather"),
        ("namaz", "salat"), ("namaj", "salat"), ("salah", "salat"), ("prarthona", "prayer"),
        ("sharangsho", "summary"), ("sarangsho", "summary"), ("brief", "briefing"),
        ("screentime", "screen time"), ("screen-time", "screen time"),
    };

    /// <summary>Folds joiners, the Bengali full stop and whitespace; lower-cases Latin letters. Rewrites command words.</summary>
    public static string Normalize(string text) => Canonicalize(text, routing: false);

    /// <summary>Normalises command words plus tool/question synonyms, for intent routing.</summary>
    public static string NormalizeForRouting(string text) => Canonicalize(text, routing: true);

    /// <summary>True when the text contains Latin letters (Banglish) rather than only Bangla script or digits.</summary>
    public static bool LooksLikeBanglish(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        foreach (var c in text)
            if (c is >= 'A' and <= 'Z' or >= 'a' and <= 'z') return true;
        return false;
    }

    // Everyday Bengali words as they are written in Latin script. None of them is a common English word, so a hit
    // means the text is Banglish rather than English.
    private static readonly System.Collections.Generic.HashSet<string> BanglishWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "ami", "amar", "amake", "amra", "amader", "tumi", "tomar", "tomake", "apni", "apnar", "apnake",
        "ki", "kemon", "keno", "kothay", "kobe", "koto", "kokhon", "kivabe", "kibhabe", "ke", "kar",
        "ache", "acho", "achen", "achi", "nai", "nei", "na", "hobe", "hoy", "hoyeche", "hoise", "holo",
        "korbo", "koro", "kori", "korte", "kore", "korchi", "korcho", "korun", "ekta", "ekti", "aj", "ajke",
        "kalke", "ekhon", "bolo", "bolun", "dao", "jabo", "jai", "valo", "bhalo", "kichu", "shob", "sob",
        "kintu", "jodi", "mone", "kaj", "shokal", "sokal", "bikel", "dupur", "kholo", "dekhao", "likho",
        "pani", "onek", "khub", "thik", "accha", "achha", "hae", "hya", "jani", "janina", "bujhi", "bujhlam",
        "dhonnobad", "shuno", "shunun", "kemne", "ekhane", "okhane", "tumar", "amr", "tmr", "kno",
    };

    /// <summary>
    /// True when Latin-script text reads as Bengali (Banglish) rather than English: at least two everyday Bengali
    /// words, or one in a very short phrase. Bangla script and plain English return false.
    /// </summary>
    public static bool IsLikelyBanglish(string text)
    {
        if (!LooksLikeBanglish(text)) return false;
        var words = Regex.Matches(text, "[A-Za-z]+");
        if (words.Count == 0) return false;
        int hits = 0;
        foreach (Match word in words)
            if (BanglishWords.Contains(word.Value)) hits++;
        return hits >= 2 || (hits == 1 && words.Count <= 3);
    }

    private static string Canonicalize(string text, bool routing)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";

        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c == '\u200C' || c == '\u200D') continue; // ZWNJ / ZWJ in Bangla conjuncts.
            sb.Append(c == '।' ? ' ' : c);
        }
        var s = Regex.Replace(sb.ToString().Trim(), @"\s+", " ").ToLowerInvariant();
        if (s.Length == 0) return "";

        foreach (var (pattern, replacement) in CommandPhrases)
            s = Regex.Replace(s, pattern, replacement, Options);

        foreach (var (word, replacement) in CommandWords)
            s = ReplaceWord(s, word, replacement);

        foreach (var (pattern, replacement) in FinalPhrases)
            s = Regex.Replace(s, pattern, replacement, Options);

        if (routing)
            foreach (var (word, replacement) in RoutingWords)
                s = ReplaceWord(s, word, replacement);

        return Regex.Replace(s.Trim(), @"\s+", " ");
    }

    private static string ReplaceWord(string text, string word, string replacement) =>
        Regex.Replace(text, @"(?<![a-z])" + Regex.Escape(word) + @"(?![a-z])", replacement, Options);
}
