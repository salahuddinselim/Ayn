using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// The Bangla front end (text to model tokens). The golden file was made by the Python code of tiny-swara with the
/// real espeak-ng program. The tests replay the recorded espeak output, so they run without the program.
/// </summary>
public class BanglaFrontendTests
{
    private static readonly string AssetDir = Path.Combine(AppContext.BaseDirectory, "bangla-voice");

    private static BanglaFrontend Frontend() =>
        BanglaFrontend.Load(Path.Combine(AssetDir, "inventory.json"), Path.Combine(AssetDir, "lexicon.json"));

    public sealed record GoldenCall(string Voice, string Input, string Stdout);

    public sealed record GoldenCase(string Text, string[] Symbols, long[] Ids, long[] Stress, string[] Unknown, List<GoldenCall> Espeak);

    private static List<GoldenCase> LoadGolden()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "bangla-golden.json");
        return JsonSerializer.Deserialize<List<GoldenCase>>(File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    public static IEnumerable<object[]> GoldenTexts() => LoadGolden().Select(g => new object[] { g.Text });

    [Theory]
    [MemberData(nameof(GoldenTexts))]
    public void Phonemize_MatchesThePythonFrontendExactly(string text)
    {
        var golden = LoadGolden().Single(g => g.Text == text);
        var recorded = golden.Espeak
            .GroupBy(call => call.Voice + "|" + call.Input.TrimEnd('\n'))
            .ToDictionary(group => group.Key, group => group.First().Stdout);
        string Replay(string piece, string voice) =>
            recorded.TryGetValue(voice + "|" + piece, out var output)
                ? output
                : throw new InvalidOperationException("No recorded espeak output for " + voice + " '" + piece + "'.");

        var result = Frontend().Phonemize(text, Replay);

        Assert.Equal(golden.Symbols, result.Symbols);
        Assert.Equal(golden.Ids, result.Ids);
        Assert.Equal(golden.Stress, result.Stress);
        Assert.Equal(golden.Unknown, result.Unknown);
    }

    [Fact]
    public void Symbols_MatchTheModelVocabulary()
    {
        var symbols = Frontend().Symbols;
        Assert.Equal(77, symbols.Count);
        Assert.Equal("<bos>", symbols[1]);
        Assert.Equal("ɾ", symbols[17]); // ɾ, the first consonant in the model's vocabulary
        Assert.Equal("iː", symbols[76]); // iː, the last symbol
    }

    [Fact]
    public void ParseEspeak_StripsLanguageTagsAndReadsStress()
    {
        var words = BanglaFrontend.ParseEspeak("(bn)_ˌa_m_i bʰ_ˈa_l_o\n");

        Assert.Equal(2, words.Count);
        Assert.Equal(new[] { ("a", 2), ("m", 0), ("i", 0) }, words[0]);
        Assert.Equal(new[] { ("bʰ", 0), ("a", 1), ("l", 0), ("o", 0) }, words[1]);
    }

    [Fact]
    public void Chunks_KeepsAbbreviationsAndDecimalsWhole()
    {
        var chunks = BanglaFrontend.Chunks("Dr. Rahman paid 3.5, ok!");

        Assert.Equal(new[] { (false, "Dr. Rahman paid 3.5"), (true, ","), (false, "ok"), (true, "!") }, chunks);
    }

    [Fact]
    public void NormalizeText_FoldsDotsDashesAndCurlyQuotes()
    {
        Assert.Equal("a…b — c \"x\"", BanglaFrontend.NormalizeText("a...b -- c “x”"));
    }

    [Fact]
    public void Phonemize_PunctuationOnly_HasNothingToSay()
    {
        Assert.Throws<NothingToPronounceException>(() => Frontend().Phonemize("!!!", (_, _) => ""));
    }

    [Fact]
    public void Phonemize_EmptyText_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => Frontend().Phonemize("   ", (_, _) => ""));
    }

    [Fact]
    public void Phonemize_UnknownSound_BecomesUnkAndIsReported()
    {
        // U+0298 (ʘ) has no mapping in the model's inventory.
        var result = Frontend().Phonemize("a", (_, _) => "ʘ_a\n");

        Assert.Contains("ʘ", result.Unknown);
        Assert.Contains("<unk>", result.Symbols);
    }
}
