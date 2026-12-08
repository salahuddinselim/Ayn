using System;
using System.Windows.Automation;
using WindowsBuddy.BuddyCapsule.Activity;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.BuddyCapsule.UI;
using WindowsBuddy.Services.Media;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// The Home player shows whether music is playing: the play/pause button changes with the state, the line under the
/// title says "Paused", and the round button never freezes the theme brush it is painted with.
/// </summary>
public class MediaPlayStateTests
{
    private static MediaViewState State(bool playing) =>
        new(true, playing, "Song", "Artist", "spotify", null,
            new MediaTrackInfo { PositionSeconds = 10, DurationSeconds = 100, UpdatedUtc = DateTime.UtcNow, Playing = playing },
            true, true, true, true, 1);

    [Theory]
    [InlineData(true, "Artist", "Artist")]
    [InlineData(false, "Artist", "Paused · Artist")]
    [InlineData(false, "", "Paused")]
    [InlineData(false, null, "Paused")]
    [InlineData(true, null, "")]
    public void Subtitle_SaysPausedOnlyWhilePaused(bool playing, string artist, string expected)
    {
        Assert.Equal(expected, MediaControlsView.Subtitle(playing, artist));
    }

    [Fact]
    public void PlayPauseButton_FollowsTheState()
    {
        StaTestThread.Run(() =>
        {
            var controls = new MediaTransportControls(ThemeTokens.Text, 24.0, ThemeTokens.Text, ThemeTokens.Inverse);
            controls.Update(State(playing: true));
            Assert.Equal("Pause", AutomationProperties.GetName(controls.PlayPause));
            Assert.Equal("Pause", controls.PlayPause.ToolTip);
            controls.Update(State(playing: false));
            Assert.Equal("Play", AutomationProperties.GetName(controls.PlayPause));
            Assert.Equal("Play", controls.PlayPause.ToolTip);
        });
    }

    [Fact]
    public void RoundPlayButton_DoesNotFreezeTheThemeBrush()
    {
        StaTestThread.Run(() =>
        {
            var view = new MediaControlsView();
            view.Refresh(State(playing: true));
            view.Measure(new System.Windows.Size(300, 66));
            view.Arrange(new System.Windows.Rect(0, 0, 300, 66));
            view.UpdateLayout();
            Assert.False(ThemeTokens.Text.IsFrozen, "The play button froze ThemeTokens.Text, which would stop theme changes.");
            Assert.False(ThemeTokens.Inverse.IsFrozen);
        });
    }

    [Fact]
    public void MusicNoteGlyph_Exists()
    {
        Assert.True(FluentIcons.Has("music_note"));
        Assert.NotNull(FluentIcons.GetGeometry("music_note", filled: true));
    }
}
