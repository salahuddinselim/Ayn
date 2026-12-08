using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Bangla speech routing: with Auto, speech that Whisper tiny reports as Bangla-like, Banglish or Bengali goes to the
/// Bangla speech model; English stays on tiny. Bangla replies must be in Bengali script.
/// </summary>
public class BanglaSpeechRoutingTests
{
    [Theory]
    [InlineData("bn")]
    [InlineData("hi")]
    [InlineData("as")]
    [InlineData("ur")]
    public void BanglaLikeDetectedLanguage_GetsABanglaPass(string detected)
    {
        Assert.True(VoiceLanguageRules.NeedsBanglaPass(detected, "some latin words", audible: true));
    }

    [Fact]
    public void Banglish_GetsABanglaPass_EvenWhenDetectedAsEnglish()
    {
        Assert.True(VoiceLanguageRules.NeedsBanglaPass("en", "ami kemon achi", audible: true));
    }

    [Fact]
    public void BengaliScriptFromTiny_GetsABanglaPass()
    {
        Assert.True(VoiceLanguageRules.NeedsBanglaPass("bn", "আমি ভালো আছি", audible: true));
        Assert.True(VoiceLanguageRules.NeedsBanglaPass(null, "আমি ভালো আছি", audible: true));
    }

    [Fact]
    public void English_StaysOnTiny()
    {
        Assert.False(VoiceLanguageRules.NeedsBanglaPass("en", "what is the weather today", audible: true));
    }

    [Fact]
    public void Empty_GetsABanglaPass_OnlyWhenAudible()
    {
        Assert.True(VoiceLanguageRules.NeedsBanglaPass("en", "", audible: true));
        Assert.False(VoiceLanguageRules.NeedsBanglaPass("en", "", audible: false));
    }

    [Fact]
    public void BanglaSpeechModels_AreInTheCatalog_ButNotChatModels()
    {
        foreach (var model in SpeechCatalog.BanglaSpeechModels)
        {
            Assert.Contains(model, AiModelCatalog.Everything);
            Assert.DoesNotContain(model, AiModelCatalog.All);
            Assert.EndsWith(".bin", model.FileName);
        }
        Assert.Equal(SpeechCatalog.WhisperBanglaLarge, SpeechCatalog.BanglaSpeechModels[0]);
    }

    [Fact]
    public void BanglaAudioContext_FitsTheRecording()
    {
        Assert.Equal(384, Transcriber.BanglaAudioContext(16000));          // 1 s: the floor
        Assert.Equal(506, Transcriber.BanglaAudioContext(16000 * 5));      // 5 s: 250 frames + 256
        Assert.Equal(1500, Transcriber.BanglaAudioContext(16000 * 40));    // longer than 30 s: the full window
        Assert.InRange(Transcriber.BanglaThreads, 2, 10);
    }

    [Theory]
    [InlineData("আজকির আবো থাকবি আজকির আবো থাকবি আজকির আবো থাকবি", "আজকির আবো থাকবি")]
    [InlineData("hello hello", "hello")]
    [InlineData("আমার পরি নামাচ কোখুন", "আমার পরি নামাচ কোখুন")]
    [InlineData("na na hobe", "na na hobe")]
    [InlineData("", "")]
    public void CollapseRepeats_RemovesWhisperLoopsOnly(string input, string expected)
    {
        Assert.Equal(expected, SpeechText.CollapseRepeats(input));
    }

    [Fact]
    public void WantsBengaliReply_FollowsTheLanguageAndWhatWasHeard()
    {
        Assert.True(VoiceLanguageRules.WantsBengaliReply(VoiceLanguageRules.Bangla, "what time is it"));
        Assert.True(VoiceLanguageRules.WantsBengaliReply(VoiceLanguageRules.Auto, "আজ কি বার"));
        Assert.False(VoiceLanguageRules.WantsBengaliReply(VoiceLanguageRules.Auto, "what time is it"));
        Assert.False(VoiceLanguageRules.WantsBengaliReply(VoiceLanguageRules.English, "আজ কি বার"));
    }

    [Theory]
    [InlineData("আকাশ নীল। আলো ছড়িয়ে পড়ে। এ", "আকাশ নীল। আলো ছড়িয়ে পড়ে।")]
    [InlineData("It is blue. Light scatters in the", "It is blue.")]
    [InlineData("Done.", "Done.")]
    [InlineData("প্রথমে খাও।\n\n3. পাও।\n\n4.", "প্রথমে খাও।\n\n3. পাও।")]
    [InlineData("no sentence end at all", "no sentence end at all")]
    [InlineData("আপনি কেমন আছেন?", "আপনি কেমন আছেন?")]
    public void TrimToLastSentence_DropsOnlyAnUnfinishedEnding(string input, string expected)
    {
        Assert.Equal(expected, SpeechText.TrimToLastSentence(input));
    }

    [Fact]
    public void BengaliFallbackReply_IsInBengaliScript()
    {
        Assert.True(SpeechText.HasBengali(VoiceAssistant.BengaliFallbackReply));
    }

    [Fact]
    public void BanglaChatHint_ShownOnlyForWeakerModels()
    {
        Assert.Null(ModelAdvisor.BanglaChatHint(AiModelCatalog.Qwen3B));
        Assert.NotNull(ModelAdvisor.BanglaChatHint(AiModelCatalog.Qwen25Small));
        Assert.NotNull(ModelAdvisor.BanglaChatHint(AiModelCatalog.Qwen05Tiny));
    }
}
