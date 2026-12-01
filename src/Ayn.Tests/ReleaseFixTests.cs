using System;
using System.Linq;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

public class ReleaseFixTests
{
    [Fact]
    public void Fajr_tomorrow_countdown_shows_hours_and_minutes()
    {
        var now = new DateTime(2026, 12, 1, 22, 30, 0);
        var fajr = new DateTime(2026, 12, 2, 5, 45, 0);

        Assert.Equal("Fajr tomorrow in 7h 15m", AynSalatService.FajrTomorrowText(now, fajr));
    }

    [Fact]
    public void Fajr_countdown_never_goes_negative()
    {
        var now = new DateTime(2026, 12, 2, 6, 0, 0);
        var fajr = new DateTime(2026, 12, 2, 5, 45, 0);

        Assert.Equal("Fajr tomorrow in 0h 0m", AynSalatService.FajrTomorrowText(now, fajr));
    }

    [Fact]
    public void Music_presets_are_monochrome_greys()
    {
        var presets = NotchConfig.MusicPresets;

        Assert.NotEmpty(presets);
        Assert.All(presets, p => Assert.True(p.Value.R == p.Value.G && p.Value.G == p.Value.B, p.Key + " is not grey"));
        Assert.Contains(presets, p => p.Key == "Pure Black");
    }
}
