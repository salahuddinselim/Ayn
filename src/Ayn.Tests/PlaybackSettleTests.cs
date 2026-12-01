using System;
using WindowsBuddy.Services.Media;
using Xunit;

namespace Ayn.Tests;

public class PlaybackSettleTests
{
    private static readonly DateTime T0 = new(2026, 12, 1, 22, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_brief_pause_shorter_than_the_hold_is_ignored()
    {
        bool? candidate = null;
        DateTime? since = null;
        bool playing = true;

        playing = PlaybackSettle.Apply(playing, false, ref candidate, ref since, T0);
        playing = PlaybackSettle.Apply(playing, true, ref candidate, ref since, T0.AddSeconds(1));

        Assert.True(playing);
        Assert.Null(candidate);
    }

    [Fact]
    public void A_pause_that_lasts_past_the_hold_is_applied()
    {
        bool? candidate = null;
        DateTime? since = null;
        bool playing = true;

        playing = PlaybackSettle.Apply(playing, false, ref candidate, ref since, T0);
        playing = PlaybackSettle.Apply(playing, false, ref candidate, ref since, T0.AddSeconds(3));

        Assert.False(playing);
    }

    [Fact]
    public void A_flicker_back_to_the_current_state_resets_the_timer()
    {
        bool? candidate = null;
        DateTime? since = null;
        bool playing = true;

        playing = PlaybackSettle.Apply(playing, false, ref candidate, ref since, T0);
        playing = PlaybackSettle.Apply(playing, true, ref candidate, ref since, T0.AddSeconds(2));
        playing = PlaybackSettle.Apply(playing, false, ref candidate, ref since, T0.AddSeconds(3));
        playing = PlaybackSettle.Apply(playing, false, ref candidate, ref since, T0.AddSeconds(4));

        // The second pause started at T0+3, so at T0+4 it has held only 1 s and must not be applied yet.
        Assert.True(playing);
    }
}
