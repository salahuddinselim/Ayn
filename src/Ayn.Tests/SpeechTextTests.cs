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
