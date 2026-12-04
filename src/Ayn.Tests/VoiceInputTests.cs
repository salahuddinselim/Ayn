using WindowsBuddy.Extras;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>Speech input: silence is never transcribed, and the language setting is normalized.</summary>
public class VoiceInputTests
{
    [Fact]
    public void ARecordingWithNoSpeech_IsNotTranscribed()
    {
        Assert.False(VoiceInputGate.ShouldTranscribe(RecordingEnd.NoSpeech, 0.0, 0.3));
    }

    [Fact]
    public void ARealQuestion_IsTranscribed()
    {
        Assert.True(VoiceInputGate.ShouldTranscribe(RecordingEnd.Silence, 1.4, 0.3));
    }

    [Fact]
    public void AClickTooShortToBeSpeech_IsNotTranscribed()
    {
        Assert.False(VoiceInputGate.ShouldTranscribe(RecordingEnd.Silence, 0.1, 0.3));
    }

    [Fact]
    public void AnInaudibleRecording_IsNotTranscribed()
    {
        Assert.False(VoiceInputGate.ShouldTranscribe(RecordingEnd.Timeout, 2.0, 0.004));
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData("bn", "bn")]
    [InlineData("auto", "auto")]
    [InlineData("", "auto")]
    [InlineData("fr", "auto")]
    [InlineData(null, "auto")]
    public void Language_NormalizesToAKnownValue(string input, string expected)
    {
        Assert.Equal(expected, VoiceLanguageRules.Normalize(input));
    }

    [Fact]
    public void Config_SanitizesAnUnknownVoiceLanguage()
    {
        var cfg = new AynExtrasConfig { VoiceLanguage = "klingon" };
        cfg.Sanitize();
        Assert.Equal("auto", cfg.VoiceLanguage);
    }
}
