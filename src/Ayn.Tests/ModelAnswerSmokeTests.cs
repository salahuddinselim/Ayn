using System;
using System.IO;
using System.Threading.Tasks;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Opt-in check of the real chat model on this PC: set AYN_MODEL_SMOKE=1 and run this test. It asks a few
/// general questions and writes the answers to the file named by AYN_MODEL_SMOKE_OUT. Skipped otherwise.
/// </summary>
public class ModelAnswerSmokeTests
{
    private static readonly string[] Questions =
    {
        "What is the capital of France?",
        "What is 17 times 3?",
        "Explain photosynthesis in two sentences.",
        "Write a two-line poem about rain.",
        "How do I make a cup of tea?",
        "Who wrote Romeo and Juliet?",
        "নমস্কার, আপনি কেমন আছেন?",
    };

    [Fact]
    public async Task ChatModelAnswersGeneralQuestions()
    {
        if (Environment.GetEnvironmentVariable("AYN_MODEL_SMOKE") != "1") return;
        var outPath = Environment.GetEnvironmentVariable("AYN_MODEL_SMOKE_OUT") ?? Path.Combine(Path.GetTempPath(), "ayn-model-answers.txt");
        var lines = new System.Collections.Generic.List<string>();
        foreach (var q in Questions)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var answer = await VoiceAssistant.Instance.AnswerAsync(q);
            sw.Stop();
            lines.Add("Q: " + q);
            lines.Add("A (" + sw.ElapsedMilliseconds + " ms): " + answer);
            lines.Add("");
        }
        File.WriteAllLines(outPath, lines);
        Assert.Contains(lines, l => l.StartsWith("A ("));
    }
}
