using WindowsBuddy.Services.Media;
using Xunit;

namespace Ayn.Tests;

public class MediaKeyRoutingTests
{
    [Theory]
    [InlineData("TrySkipNextAsync", 0xB0)]
    [InlineData("TrySkipPreviousAsync", 0xB1)]
    [InlineData("toggle", 0xB3)]
    public void Each_command_maps_to_its_virtual_media_key(string method, byte expected)
    {
        Assert.Equal(expected, MediaKeyRouting.VirtualKeyFor(method));
    }

    [Fact]
    public void Seek_has_no_media_key()
    {
        Assert.Null(MediaKeyRouting.VirtualKeyFor("TryChangePlaybackPositionAsync"));
    }

    [Theory]
    [InlineData(false, true, true)]   // no session
    [InlineData(true, false, false)]  // session does not advertise the action
    [InlineData(true, true, false)]   // call returned false or timed out
    public void Falls_back_when_the_session_API_cannot_do_the_job(bool sessionFound, bool supported, bool accepted)
    {
        Assert.True(MediaKeyRouting.ShouldFallBack("TrySkipNextAsync", sessionFound, supported, accepted, isSeek: false));
    }

    [Fact]
    public void Does_not_fall_back_when_the_session_accepted_the_command()
    {
        Assert.False(MediaKeyRouting.ShouldFallBack("toggle", sessionFound: true, supported: true, accepted: true, isSeek: false));
    }

    [Fact]
    public void Seeks_never_fall_back_because_a_media_key_cannot_seek()
    {
        Assert.False(MediaKeyRouting.ShouldFallBack("TryChangePlaybackPositionAsync", sessionFound: false, supported: false, accepted: false, isSeek: true));
    }
}
