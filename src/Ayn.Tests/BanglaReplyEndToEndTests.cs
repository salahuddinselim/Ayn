using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Opt-in check that Bangla questions get spoken Bangla answers from the real chat model. Set AYN_BANGLA_REPLY_E2E=1
/// and AYN_DATA_DIR to a sandbox with a chat model in its models folder. Every reply must be in Bengali script (the
/// Bangla voice can only read Bengali script). Results go to AYN_BANGLA_REPLY_E2E_OUT. Skipped otherwise.
/// </summary>
public class BanglaReplyEndToEndTests
{
    private static readonly string[] Questions =
    {
        "আকাশ নীল কেন?",
        "ভালো ঘুমের জন্য কী করা উচিত?",
        "ami kivabe pora shuru korbo",
    };

    [Fact]
    public async Task BanglaQuestions_GetBengaliScriptReplies()
    {
        if (Environment.GetEnvironmentVariable("AYN_BANGLA_REPLY_E2E") != "1") return;
        var outPath = Environment.GetEnvironmentVariable("AYN_BANGLA_REPLY_E2E_OUT") ?? Path.Combine(Path.GetTempPath(), "ayn-bangla-reply-e2e.txt");
        var lines = new List<string>();
        int bengali = 0;
        try
        {
            foreach (var question in Questions)
            {
                var clock = Stopwatch.StartNew();
                var reply = await VoiceAssistant.Instance.AnswerAsync(question);
                if (SpeechText.HasBengali(reply)) bengali++;
                lines.Add($"{clock.ElapsedMilliseconds} ms, fallback={reply == VoiceAssistant.BengaliFallbackReply}: {question} => {reply}");
            }
        }
        finally
        {
            File.WriteAllLines(outPath, lines);
        }
        Assert.Equal(Questions.Length, bengali);
    }
}
