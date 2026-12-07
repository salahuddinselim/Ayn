using System;
using System.Linq;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>What the voice reads aloud: markdown, links, code and emoji are removed, and long replies end on a sentence.</summary>
public class SpeechTextTests
{
    [Fact]
    public void Clean_RemovesMarkdownLinksAndCode()
    {
        var spoken = SpeechText.Clean("**Done.** See [the docs](https://example.com/x) for `ayn --help`.\n- first item\n```\ncode here\n```");

        Assert.DoesNotContain("*", spoken);
        Assert.DoesNotContain("`", spoken);
        Assert.DoesNotContain("http", spoken);
        Assert.DoesNotContain("code here", spoken);
        Assert.Contains("the docs", spoken);
        Assert.Contains("first item", spoken);
    }

    [Fact]
    public void Clean_DropsEmoji()
    {
        Assert.Equal("Great job", SpeechText.Clean("Great job ✅"));
    }

    [Fact]
    public void Clean_EmptyOrWhitespace_IsEmpty()
    {
        Assert.Equal("", SpeechText.Clean("   "));
        Assert.Equal("", SpeechText.Clean(null));
    }

    [Fact]
    public void Clean_CapsLongRepliesAtASentence()
    {
        var text = string.Concat(Enumerable.Repeat("This is a sentence. ", 100));

        var spoken = SpeechText.Clean(text);

        Assert.True(spoken.Length <= SpeechText.MaxLength);
        Assert.EndsWith(".", spoken);
    }

    [Fact]
    public void HasBengali_DetectsBengaliScript()
    {
        Assert.True(SpeechText.HasBengali("আমি ভালো আছি"));
        Assert.False(SpeechText.HasBengali("I am fine"));
        Assert.False(SpeechText.HasBengali(null));
    }
}

public class BanglaVoiceRoutingTests
{
    [Theory]
    [InlineData("ami kemon achi", true)]
    [InlineData("ajke amar calendar e ki ache", true)]
    [InlineData("kemon acho", true)]
    [InlineData("what is on my calendar today", false)]
    [InlineData("open whatsapp", false)]
    [InlineData("আমি ভালো আছি", false)]
    [InlineData("", false)]
    public void Banglish_IsToldApartFromEnglish(string text, bool expected) =>
        Assert.Equal(expected, Ayn.Agent.BanglishNormalizer.IsLikelyBanglish(text));

    [Theory]
    [InlineData("ajke amar calendar e ki ache")]
    [InlineData("আজ আমার কী কাজ আছে")]
    public void AutoVoice_BanglaOrBanglishRequest_GetsABengaliScriptReply(string heard) =>
        Assert.Equal(VoiceLanguageRules.ReplyRule(VoiceLanguageRules.Bangla), VoiceLanguageRules.ReplyRuleFor(VoiceLanguageRules.Auto, heard));

    [Fact]
    public void AutoVoice_EnglishRequest_KeepsTheUsersLanguage() =>
        Assert.Equal(VoiceLanguageRules.ReplyRule(VoiceLanguageRules.Auto), VoiceLanguageRules.ReplyRuleFor(VoiceLanguageRules.Auto, "what time is it"));

    [Fact]
    public void FixedEnglish_IsNotOverriddenByABanglishRequest() =>
        Assert.Equal(VoiceLanguageRules.ReplyRule(VoiceLanguageRules.English), VoiceLanguageRules.ReplyRuleFor(VoiceLanguageRules.English, "ami kemon achi"));

    [Theory]
    [InlineData("আজ তাপমাত্রা 31°C।", "আজ তাপমাত্রা 31 ডিগ্রি সেলসিয়াস।")]
    [InlineData("It is 72 °F outside.", "It is 72 degrees Fahrenheit outside.")]
    public void Degrees_AreSpokenAsWords(string reply, string spoken) =>
        Assert.Equal(spoken, SpeechText.Clean(reply));
}
