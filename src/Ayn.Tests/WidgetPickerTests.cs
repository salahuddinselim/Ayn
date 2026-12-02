using WindowsBuddy.Tools;
using WindowsBuddy.BuddyCapsule.UI;
using Xunit;

namespace Ayn.Tests;

/// <summary>Home widgets with no dock tab (Now Playing, Water) must be offered in the picker.</summary>
public class WidgetPickerTests
{
    [Fact]
    public void NowPlaying_HasAPickerEntryWithItsName()
    {
        var tool = new WidgetOnlyTool("music");
        Assert.Equal("music", tool.Id);
        Assert.Equal("Now Playing", tool.DisplayName);
    }

    [Fact]
    public void EveryHomeWidget_IsAllowedOnHome()
    {
        Assert.Contains("music", NotchEditing.Widgets);
        Assert.Contains("water", NotchEditing.Widgets);
    }
}
