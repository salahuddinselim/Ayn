using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Real model checks. They run only when the model file is present, so the suite still passes on a clean machine.
/// Results are written to %TEMP%\ayn-llm-results.txt for review.
/// </summary>
public class LocalModelSmokeTests
{
    private static readonly string[] Prompts =
    {
        "বাংলায় সংক্ষেপে বলো, আজকের পরিকল্পনা কীভাবে গোছাবো?",
        "In one short sentence, what is a good first step to plan my day?",
    };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Model_AnswersBanglaAndEnglish(int index)
    {
        var model = index == 0 ? AiModelCatalog.Qwen25Small : AiModelCatalog.Gemma1B;
        // Opt-in: native model loading can abort the test host, so run only when AYN_RUN_LLM_TESTS=1.
        if (Environment.GetEnvironmentVariable("AYN_RUN_LLM_TESTS") != "1") return;
        if (!AiModelCatalog.IsDownloaded(model)) return; // not downloaded on this machine

        var results = new StringBuilder();
        var before = Process.GetCurrentProcess().WorkingSet64;
        var sw = Stopwatch.StartNew();
        using var chat = new LocalChat();
        await chat.LoadAsync(model);
        var loadSeconds = sw.Elapsed.TotalSeconds;
        var afterLoad = Process.GetCurrentProcess().WorkingSet64;
        results.AppendLine($"== {model.Name}  load {loadSeconds:F1}s  RAM +{(afterLoad - before) / 1048576} MB");

        foreach (var prompt in Prompts)
        {
            sw.Restart();
            var reply = await chat.AskAsync(prompt, maxTokens: 160);
            results.AppendLine($"Q: {prompt}");
            results.AppendLine($"A ({sw.Elapsed.TotalSeconds:F1}s): {reply}");
            Assert.False(string.IsNullOrWhiteSpace(reply));
        }
        results.AppendLine();
        File.AppendAllText(Path.Combine(Path.GetTempPath(), "ayn-llm-results.txt"), results.ToString());
    }
}
