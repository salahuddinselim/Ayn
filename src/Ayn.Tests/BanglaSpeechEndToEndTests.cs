using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Opt-in end-to-end check of Bangla hearing with real models. Set AYN_BANGLA_E2E=1 and AYN_DATA_DIR to a sandbox
/// whose models folder holds ggml-tiny.bin, tiny-swara-int8.onnx and at least one Bangla speech model.
/// The Bangla voice speaks known sentences, the app's Transcriber hears them on Bangla and on Auto, and an English
/// sentence on Auto must stay English. Results and timings go to AYN_BANGLA_E2E_OUT. Skipped otherwise.
/// </summary>
public class BanglaSpeechEndToEndTests
{
    private static readonly string[] Sentences =
    {
        "আমি ভালো আছি, আপনাকে ধন্যবাদ।",
        "আজকের আবহাওয়া কেমন থাকবে?",
        "আমার পরের নামাজ কখন?",
        "আজ একটা মিটিং আছে, দুপুর দুইটায়।",
    };

    [Fact]
    public async Task BanglaSpeech_IsHeardAsBengaliScript_AndEnglishStaysEnglish()
    {
        if (Environment.GetEnvironmentVariable("AYN_BANGLA_E2E") != "1") return;
        var outPath = Environment.GetEnvironmentVariable("AYN_BANGLA_E2E_OUT") ?? Path.Combine(Path.GetTempPath(), "ayn-bangla-e2e.txt");
        Assert.True(AiModelCatalog.IsDownloaded(SpeechCatalog.WhisperTiny), "Whisper tiny is missing from the sandbox.");
        Assert.True(BanglaVoice.IsReady, "The Bangla voice is missing from the sandbox.");
        var model = SpeechCatalog.InstalledBanglaSpeechModel();
        Assert.NotNull(model);

        var lines = new List<string> { "Bangla speech model: " + model.Id };
        using var transcriber = new Transcriber();
        await transcriber.LoadAsync();

        int bengaliHits = 0, total = 0;
        foreach (var sentence in Sentences)
        {
            var samples = await BanglaVoice.Shared.SynthesizeAsync(sentence, "BF");
            var pcm = BanglaRoundTripSmokeTests.ToPcm16k(Pad(samples, BanglaVoice.SampleRate), BanglaVoice.SampleRate);
            foreach (var language in new[] { VoiceLanguageRules.Bangla, VoiceLanguageRules.Auto })
            {
                var clock = Stopwatch.StartNew();
                var heard = await transcriber.TranscribeAsync(pcm, default, language);
                total++;
                if (SpeechText.HasBengali(heard)) bengaliHits++;
                lines.Add($"[{language}] {clock.ElapsedMilliseconds} ms, audio {pcm.Length / 32000.0:0.0} s, overlap {Overlap(sentence, heard):0%}: {sentence} => {heard}");
            }
        }

        // English on Auto must stay on tiny and come back in Latin letters.
        var english = SynthesizeEnglish("What is on my calendar today?");
        var englishClock = Stopwatch.StartNew();
        var heardEnglish = await transcriber.TranscribeAsync(english, default, VoiceLanguageRules.Auto);
        lines.Add($"[auto, English] {englishClock.ElapsedMilliseconds} ms: {heardEnglish}");
        lines.Add($"Bengali script in {bengaliHits} of {total} Bangla passes.");
        File.WriteAllLines(outPath, lines);

        Assert.Equal(total, bengaliHits);
        Assert.False(SpeechText.HasBengali(heardEnglish), "English speech on Auto came back in Bengali script.");
        Assert.Contains("calendar", heardEnglish, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Half a second of silence on each side, like a real recording.</summary>
    private static float[] Pad(float[] samples, int rate)
    {
        var pad = new float[rate / 2];
        return pad.Concat(samples).Concat(pad).ToArray();
    }

    /// <summary>Share of the expected Bengali letters that came back (order ignored). A rough accuracy hint, not a WER.</summary>
    private static double Overlap(string expected, string heard)
    {
        var want = expected.Where(c => c >= 'ঀ' && c <= '৿').ToList();
        if (want.Count == 0) return 0;
        var got = heard.Where(c => c >= 'ঀ' && c <= '৿').ToList();
        int hits = 0;
        foreach (var c in want)
        {
            int i = got.IndexOf(c);
            if (i < 0) continue;
            hits++;
            got.RemoveAt(i);
        }
        return hits / (double)want.Count;
    }

    private static byte[] SynthesizeEnglish(string text)
    {
        var wav = Path.Combine(Path.GetTempPath(), "ayn-bangla-e2e-english.wav");
        using (var synth = new SpeechSynthesizer())
        {
            synth.SetOutputToWaveFile(wav, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
            synth.Speak(text);
        }
        return BanglaRoundTripSmokeTests.ResampleTo16kPcm(wav);
    }
}
