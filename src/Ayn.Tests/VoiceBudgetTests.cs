using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>The spoken reply stays short: a smaller token budget and a prompt that asks for brief answers.</summary>
public class VoiceBudgetTests
{
    [Fact]
    public void SpokenReplyBudget_IsSmallEnoughToKeepSpeechQuick()
    {
        Assert.InRange(VoiceAssistant.ReplyTokenBudget, 60, 150);
    }

    [Fact]
    public void Prompt_AsksForShortPlainAnswers()
    {
        Assert.Contains("at most two or three short sentences", VoiceAssistant.VoiceSystemPrompt);
        Assert.Contains("no markdown", VoiceAssistant.VoiceSystemPrompt);
    }
}
