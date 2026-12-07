using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Opt-in: set AYN_BANGLA_DIAG to an output file. Phonemizes and synthesizes realistic assistant replies (times,
/// digits, English words, markdown) and writes the unknown phones and timings, so a weak spot is found by data.
/// </summary>
public class BanglaVoiceDiagnosticsTests
{
    public static readonly string[] Replies =
    {
        "আপনার পরের মিটিং দুপুর 2:30 এ।",
        "আজ তাপমাত্রা 31°C, বৃষ্টি হতে পারে।",
        "আপনার ৩টা নতুন ইমেইল আছে।",
        "ঠিক আছে, আমি WhatsApp খুলছি।",
        "আপনি আজ 5 ঘণ্টা 20 মিনিট স্ক্রিনে ছিলেন।",
        "আসরের নামাজ বিকেল 4:15 মিনিটে।",
        "নোটে লিখে রাখলাম: কাল সকালে Rahim কে ফোন করতে হবে।",
        "আমি আপনার ক্যালেন্ডার দেখেছি। আজ কোনো ইভেন্ট নেই। আপনি কি নতুন কিছু যোগ করতে চান?",
    };

    [Fact]
    public async Task RealisticReplies_PhonemizeWithoutUnknowns_AndReportTimings()
    {
        var output = Environment.GetEnvironmentVariable("AYN_BANGLA_DIAG");
        if (string.IsNullOrEmpty(output)) return;
        var frontend = BanglaFrontend.Load(Path.Combine(BanglaVoice.AssetsFolder, "inventory.json"), Path.Combine(BanglaVoice.AssetsFolder, "lexicon.json"));
        var lines = new List<string>();
        foreach (var reply in Replies)
        {
            var spoken = SpeechText.Clean(reply);
            var phones = frontend.Phonemize(spoken, (piece, voice) =>
            {
                var raw = EspeakNgRunner.Phonemize(BanglaVoice.EspeakExe, BanglaVoice.EspeakFolder, BanglaVoice.EspeakDataFolder, voice, piece);
                lines.Add("    espeak[" + voice + "] '" + piece + "' => " + raw.Trim());
                return raw;
            });
            var clock = Stopwatch.StartNew();
            var first = BanglaVoice.SplitSentences(spoken).First();
            await BanglaVoice.Shared.SynthesizeAsync(first, "BF");
            long firstMs = clock.ElapsedMilliseconds;
            clock.Restart();
            var all = await BanglaVoice.Shared.SynthesizeAsync(spoken, "BF");
            lines.Add(reply + " | unknown=[" + string.Join(" ", phones.Unknown) + "] first-sentence=" + firstMs + "ms all=" + clock.ElapsedMilliseconds + "ms audio=" + (all.Length * 1000 / BanglaVoice.SampleRate) + "ms");
        }
        File.WriteAllLines(output, lines);
    }
}
