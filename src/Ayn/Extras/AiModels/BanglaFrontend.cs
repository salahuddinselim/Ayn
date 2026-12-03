using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>Runs espeak-ng for one piece of text and returns its raw output (the caller decides how).</summary>
public delegate string EspeakPhonemes(string piece, string voice);

/// <summary>The token ids and stress values the tiny-swara model takes as input.</summary>
public sealed record BanglaPhonemes(string[] Symbols, long[] Ids, long[] Stress, string[] Unknown);

/// <summary>Thrown when the text has no word, number or letter to say.</summary>
public sealed class NothingToPronounceException : Exception
{
    public NothingToPronounceException() : base("The text has nothing to pronounce.") { }
}

/// <summary>
/// C# port of the tiny-swara Bengali front end (tiny_voca/text.py, espeak mode). The symbols, ids and stress
/// values must match the Python code exactly, because the model was trained on them. The tests check this
/// against golden output produced by the Python code.
/// </summary>
public sealed class BanglaFrontend
{
    private const string Pad = "<pad>", Bos = "<bos>", Eos = "<eos>", Sp = "<sp>", Unk = "<unk>";
    private static readonly string[] Specials = { Pad, Bos, Eos, Sp, Unk };
    private static readonly string[] Punctuation = { ",", ".", "?", "!", ";", ":", "\"", "'", "(", ")", "—", "…" };
    private static readonly HashSet<string> Abbreviations = new() { "mr", "mrs", "ms", "dr", "prof", "st", "jr", "sr", "vs", "etc" };
    private static readonly Dictionary<char, string> Quotes = new()
    {
        ['‘'] = "'", ['’'] = "'", ['‚'] = "'", ['‛'] = "'", ['`'] = "'", ['´'] = "'",
        ['“'] = "\"", ['”'] = "\"", ['„'] = "\"", ['‟'] = "\"", ['«'] = "\"", ['»'] = "\"",
        ['–'] = "—", ['―'] = "—", ['।'] = ".", ['॥'] = ".",
        ['['] = "(", ['{'] = "(", [']'] = ")", ['}'] = ")",
    };
    private static readonly Regex LanguageTag = new(@"\((?:_?[a-z0-9]_?){2,3}(?:-(?:_?[a-z0-9]_?)+)*\)");
    private static readonly Regex LatinRun = new(@"[A-Za-z][A-Za-z']*");
    private static readonly Regex TrailingWord = new(@"([A-Za-z]+)$");
    private static readonly Regex SentenceEnd = new(@"[.!?।…][""'’”)\]]*$");
    private static readonly (string Mark, int Level)[] StressMarks = { ("ˈ", 1), ("ˌ", 2) };
    private const string Separator = "_";
    private const string EspeakVoiceFallback = "bn";

    private readonly string _defaultVoice;
    private readonly HashSet<string> _phones;
    private readonly HashSet<string> _vowels;
    private readonly Dictionary<string, string[]> _fallback;
    private readonly Dictionary<string, string> _lexicon;
    private readonly Dictionary<string, long> _symbolToId = new();
    private readonly string[] _symbols;

    private BanglaFrontend(string defaultVoice, string[] consonants, string[] vowels,
        Dictionary<string, string[]> fallback, Dictionary<string, string> lexicon)
    {
        _defaultVoice = defaultVoice;
        _phones = new HashSet<string>(consonants.Concat(vowels), StringComparer.Ordinal);
        _vowels = new HashSet<string>(vowels, StringComparer.Ordinal);
        _fallback = fallback;
        _lexicon = lexicon;
        _symbols = Specials.Concat(Punctuation).Concat(consonants).Concat(vowels).ToArray();
        // Same as the Python dict: a repeated symbol keeps its last index.
        for (int i = 0; i < _symbols.Length; i++) _symbolToId[_symbols[i]] = i;
    }

    /// <summary>The symbol inventory, in model order.</summary>
    public IReadOnlyList<string> Symbols => _symbols;

    /// <summary>Loads the inventory (inventory.json) and the Latin-word lexicon (lexicon.json) from the files shipped with Ayn.</summary>
    public static BanglaFrontend Load(string inventoryPath, string lexiconPath)
    {
        using var inventory = JsonDocument.Parse(File.ReadAllText(inventoryPath, Encoding.UTF8));
        var root = inventory.RootElement;
        var fallback = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var pair in root.GetProperty("fallback").EnumerateObject())
        {
            fallback[pair.Name] = pair.Value.EnumerateArray().Select(e => e.GetString()!).ToArray();
        }
        using var lexiconDoc = JsonDocument.Parse(File.ReadAllText(lexiconPath, Encoding.UTF8));
        var lexicon = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in lexiconDoc.RootElement.EnumerateObject())
        {
            lexicon[pair.Name.ToLowerInvariant()] = pair.Value.GetString() ?? "";
        }
        return new BanglaFrontend(
            root.GetProperty("voice").GetString() ?? EspeakVoiceFallback,
            root.GetProperty("consonants").EnumerateArray().Select(e => e.GetString()!).ToArray(),
            root.GetProperty("vowels").EnumerateArray().Select(e => e.GetString()!).ToArray(),
            fallback,
            lexicon);
    }

    /// <summary>Text to model input. <paramref name="espeak"/> produces the phonemes for each piece.</summary>
    public BanglaPhonemes Phonemize(string text, EspeakPhonemes espeak)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Text must not be empty.", nameof(text));
        var pieces = new List<Piece>();
        foreach (var (isPunctuation, piece) in Chunks(NormalizeText(text)))
        {
            pieces.Add(isPunctuation ? Piece.Mark(piece) : Piece.FromWords(EspeakMixed(piece, espeak)));
        }
        return Tokenize(pieces);
    }

    public static string NormalizeText(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormKC);
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (Quotes.TryGetValue(c, out var replacement)) sb.Append(replacement);
            else sb.Append(c);
        }
        var t = Regex.Replace(sb.ToString(), @"\.{3,}", "…");
        t = Regex.Replace(t, @"-{2,}|\s-\s", "—");
        return Regex.Replace(t, @"\s+", " ").Trim();
    }

    public static List<(bool IsPunctuation, string Piece)> Chunks(string text)
    {
        var result = new List<(bool, string)>();
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (!Array.Exists(Punctuation, p => p.Length == 1 && p[0] == c)) continue;
            char previous = i > 0 ? text[i - 1] : '\0';
            char following = i + 1 < text.Length ? text[i + 1] : '\0';
            if (c == '\'' && char.IsLetterOrDigit(previous) && char.IsLetterOrDigit(following)) continue;
            if ((c == '.' || c == ',' || c == ':') && char.IsDigit(previous) && char.IsDigit(following)) continue;
            if (c == '.')
            {
                var word = TrailingWord.Match(text.Substring(0, i));
                if (word.Success && Abbreviations.Contains(word.Groups[1].Value.ToLowerInvariant())) continue;
                if (char.IsLetter(previous) && char.IsLetter(following)) continue;
            }
            var before = text.Substring(start, i - start).Trim();
            if (before.Length > 0) result.Add((false, before));
            result.Add((true, c.ToString()));
            start = i + 1;
        }
        var tail = text.Substring(start).Trim();
        if (tail.Length > 0) result.Add((false, tail));
        return result;
    }

    private List<List<(string Phone, int Stress)>> EspeakMixed(string piece, EspeakPhonemes espeak)
    {
        var words = new List<List<(string, int)>>();
        int position = 0;
        foreach (Match match in LatinRun.Matches(piece))
        {
            var prefix = piece.Substring(position, match.Index - position);
            if (prefix.Trim().Length > 0) words.AddRange(ParseEspeak(espeak(prefix, _defaultVoice)));
            var latin = match.Value;
            if (_lexicon.TryGetValue(latin.ToLowerInvariant(), out var bengali) && bengali.Length > 0)
            {
                words.AddRange(ParseEspeak(espeak(bengali, EspeakVoiceFallback)));
            }
            else
            {
                words.AddRange(ParseEspeak(espeak(latin, "en-us")));
            }
            position = match.Index + match.Length;
        }
        var suffix = piece.Substring(position);
        if (suffix.Trim().Length > 0) words.AddRange(ParseEspeak(espeak(suffix, _defaultVoice)));
        return words;
    }

    /// <summary>Parses espeak-ng's --ipa --sep output into words of (phone, stress) pairs.</summary>
    public static List<List<(string Phone, int Stress)>> ParseEspeak(string output)
    {
        var words = new List<List<(string, int)>>();
        var cleaned = LanguageTag.Replace(output ?? "", "");
        foreach (var word in cleaned.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var units = new List<(string, int)>();
            foreach (var rawUnit in word.Split(Separator))
            {
                var unit = rawUnit;
                int stress = 0;
                foreach (var (mark, level) in StressMarks)
                {
                    if (unit.Contains(mark, StringComparison.Ordinal))
                    {
                        stress = stress != 0 ? stress : level;
                        unit = unit.Replace(mark, "", StringComparison.Ordinal);
                    }
                }
                var kept = new string(unit.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format && c != '(' && c != ')').ToArray());
                if (kept.Length > 0) units.Add((kept, stress));
            }
            if (units.Count > 0) words.Add(units);
        }
        return words;
    }

    /// <summary>Maps one espeak phoneme to inventory phones, or null when there is no mapping.</summary>
    private string[]? Canonical(string phone)
    {
        if (_phones.Contains(phone)) return new[] { phone };
        if (_fallback.TryGetValue(phone, out var direct)) return direct;
        var decomposed = phone.Normalize(NormalizationForm.FormD);
        var stripped = new string(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        foreach (var candidate in new[] { stripped, stripped.Replace("ː", ""), stripped + "ː" })
        {
            if (candidate != phone && _phones.Contains(candidate)) return new[] { candidate };
            if (candidate != phone && _fallback.TryGetValue(candidate, out var mapped)) return mapped;
        }
        return null;
    }

    private BanglaPhonemes Tokenize(List<Piece> pieces)
    {
        var symbols = new List<string> { Bos };
        var stress = new List<int> { 0 };
        var unknown = new List<string>();
        foreach (var piece in pieces)
        {
            if (piece.IsPunctuation)
            {
                if (symbols[^1] != piece.Symbol)
                {
                    symbols.Add(piece.Symbol);
                    stress.Add(0);
                }
                continue;
            }
            foreach (var word in piece.Words!)
            {
                if (_phones.Contains(symbols[^1]) || symbols[^1] == Unk)
                {
                    symbols.Add(Sp);
                    stress.Add(0);
                }
                foreach (var (phone, level) in word)
                {
                    var mapped = Canonical(phone);
                    if (mapped == null)
                    {
                        unknown.Add(phone);
                        mapped = new[] { Unk };
                    }
                    int carrier = Array.FindIndex(mapped, m => _vowels.Contains(m));
                    if (carrier < 0) carrier = 0;
                    for (int index = 0; index < mapped.Length; index++)
                    {
                        symbols.Add(mapped[index]);
                        stress.Add(index == carrier ? level : 0);
                    }
                }
            }
        }
        symbols.Add(Eos);
        stress.Add(0);
        if (!symbols.Any(s => _phones.Contains(s) || s == Unk)) throw new NothingToPronounceException();
        return new BanglaPhonemes(
            symbols.ToArray(),
            symbols.Select(s => _symbolToId.TryGetValue(s, out var id) ? id : _symbolToId[Unk]).ToArray(),
            stress.Select(v => (long)v).ToArray(),
            unknown.ToArray());
    }

    private sealed record Piece(bool IsPunctuation, string Symbol, List<List<(string Phone, int Stress)>>? Words)
    {
        public static Piece Mark(string symbol) => new(true, symbol, null);
        public static Piece FromWords(List<List<(string Phone, int Stress)>> words) => new(false, "", words);
    }
}
