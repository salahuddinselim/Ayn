using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>End-of-speech detection: a pause after speech ends the recording, a fixed window does not.</summary>
public class SpeechEndpointerTests
{
    private static void Feed(SpeechEndpointer ep, double level, int ms)
    {
        for (int t = 0; t < ms; t += SpeechEndpointer.ChunkMs)
        {
            if (ep.Feed(level)) return;
        }
    }

    [Fact]
    public void ASpokenQuestionThenPause_EndsAtTheSilence_NotTheWindow()
    {
        var ep = new SpeechEndpointer(silenceMs: 800, minSpeechMs: 300, maxMs: 8000);
        Feed(ep, 0.002, 300);      // calibration: quiet room
        Feed(ep, 0.2, 2000);       // two seconds of speech
        Feed(ep, 0.002, 2000);     // then quiet

        Assert.Equal(RecordingEnd.Silence, ep.Reason);
        Assert.True(ep.ElapsedMs < 3500, "stopped at " + ep.ElapsedMs + " ms, expected about 3 s");
        Assert.True(ep.SpeechMs >= 1900);
    }

    [Fact]
    public void ASilentRoom_EndsAsNoSpeech()
    {
        var ep = new SpeechEndpointer(noSpeechMs: 4000, maxMs: 8000);
        Feed(ep, 0.002, 10000);

        Assert.Equal(RecordingEnd.NoSpeech, ep.Reason);
        Assert.True(ep.ElapsedMs <= 4100);
    }

    [Fact]
    public void SpeechThatKeepsGoing_EndsAtTheMaximum()
    {
        var ep = new SpeechEndpointer(maxMs: 4000);
        Feed(ep, 0.002, 300);
        Feed(ep, 0.2, 10000);

        Assert.Equal(RecordingEnd.Timeout, ep.Reason);
        Assert.True(ep.ElapsedMs <= 4100);
    }

    [Fact]
    public void ABriefClick_IsIgnored_AndDoesNotEndTheRecording()
    {
        var ep = new SpeechEndpointer(silenceMs: 800, minSpeechMs: 300, maxMs: 6000, noSpeechMs: 3000);
        Feed(ep, 0.002, 300);
        Feed(ep, 0.2, 100);        // a 100 ms click
        Feed(ep, 0.002, 1200);     // quiet, but the click was too short to count as speech

        Assert.NotEqual(RecordingEnd.Silence, ep.Reason);
    }

    [Fact]
    public void AChunkOfNoise_BelowTheThreshold_CountsAsQuiet()
    {
        var ep = new SpeechEndpointer(noSpeechMs: 4000, maxMs: 8000);
        Feed(ep, 0.01, 300);       // calibration sets the threshold near 0.04
        Feed(ep, 0.02, 4000);      // still below the threshold for the full no-speech limit

        Assert.Equal(RecordingEnd.NoSpeech, ep.Reason);
    }

    [Fact]
    public void AfterItStops_FeedKeepsReturningTrue()
    {
        var ep = new SpeechEndpointer(maxMs: 1000, noSpeechMs: 1000);
        Feed(ep, 0.002, 1100);
        Assert.True(ep.Feed(0.5));
    }
}
