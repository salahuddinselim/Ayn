using System;
using System.Text.RegularExpressions;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// Turns a chat reply into text that reads well when spoken: no markdown symbols, no links, no code, no emoji,
/// and a length cap that ends on a sentence.
/// </summary>
public static class SpeechText
{
    public const int MaxLength = 600;

    private static readonly Regex CodeBlock = new(@"```.*?```", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Link = new(@"\[([^\]]+)\]\([^)]*\)", RegexOptions.Compiled);
    private static readonly Regex Url = new(@"https?://\S+", RegexOptions.Compiled);
    private static readonly Regex Bullet = new(@"^\s*(?:[-+*]|\d+[.)])\s+", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex Markup = new(@"[*_`~#>|]+", RegexOptions.Compiled);
    private static readonly Regex Symbols = new(@"[\p{So}\p{Cs}]", RegexOptions.Compiled);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex Degrees = new(@"([0-9০-৯])\s*°\s*([CcFf])?", RegexOptions.Compiled);
    private static readonly Regex BengaliScript = new(@"[\u0980-\u09FF]", RegexOptions.Compiled);

    /// <summary>
    /// Collapses text that is one phrase said over and over ("a b a b a b" becomes "a b"). Whisper sometimes loops on
    /// short audio, and the loop would be answered and read aloud as if the user had said it.
    /// </summary>
    public static string CollapseRepeats(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text ?? "";
        var words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        for (int size = 1; size <= words.Length / 2; size++)
        {
            if (words.Length % size != 0) continue;
            bool repeats = true;
            for (int i = size; i < words.Length && repeats; i++)
                repeats = string.Equals(words[i], words[i % size], StringComparison.Ordinal);
            if (repeats) return string.Join(" ", words, 0, size);
        }
        return text;
    }

    /// <summary>
    /// Drops an unfinished last sentence, as left when a reply runs out of tokens ("... ঘুমের জন্য এ"). Text with no
    /// complete sentence is returned unchanged, so a short reply is never emptied.
    /// </summary>
    public static string TrimToLastSentence(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text ?? "";
        // An empty list item left at the end (a last line of just "4.") is not a sentence; it would be read as a lone number.
        var trimmed = EmptyListItemAtEnd.Replace(text.TrimEnd(), "").TrimEnd();
        if (trimmed.Length == 0) return text.Trim();
        if (IsSentenceEnd(trimmed[^1])) return trimmed;
        for (int i = trimmed.Length - 2; i > 0; i--)
        {
            if (IsSentenceEnd(trimmed[i])) return trimmed.Substring(0, i + 1);
        }
        return trimmed;
    }

    private static readonly Regex EmptyListItemAtEnd = new(@"(?:^|\n)\s*(?:[0-9০-৯]+[.)]|[-*•])\s*$", RegexOptions.Compiled);

    private static bool IsSentenceEnd(char c) => c is '.' or '!' or '?' or '।' or '…' or '"' or ')';

    public static bool HasBengali(string text) => !string.IsNullOrEmpty(text) && BengaliScript.IsMatch(text);

    public static string Clean(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var s = CodeBlock.Replace(text, " ");
        s = Link.Replace(s, "$1");
        s = Url.Replace(s, " ");
        s = Bullet.Replace(s, "");
        s = Markup.Replace(s, " ");
        // The degree sign is a symbol and would be dropped, leaving "31 C" read as a letter.
        bool bengali = HasBengali(s);
        s = Degrees.Replace(s, m => m.Groups[1].Value + (m.Groups[2].Value.ToUpperInvariant() == "F"
            ? (bengali ? " ডিগ্রি ফারেনহাইট" : " degrees Fahrenheit")
            : (bengali ? " ডিগ্রি সেলসিয়াস" : " degrees Celsius")));
        s = Symbols.Replace(s, " ");
        s = Spaces.Replace(s, " ").Trim();
        return Cap(s);
    }

    /// <summary>Cuts a long reply at its last sentence end, or at a word boundary when there is none near the limit.</summary>
    private static string Cap(string s)
    {
        if (s.Length <= MaxLength) return s;
        var window = s.Substring(0, MaxLength);
        int sentence = window.LastIndexOfAny(new[] { '.', '!', '?' });
        if (sentence >= MaxLength / 2) return window.Substring(0, sentence + 1);
        int space = window.LastIndexOf(' ');
        return (space > 0 ? window.Substring(0, space) : window) + ".";
    }
}
