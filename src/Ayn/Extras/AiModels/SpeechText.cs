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
