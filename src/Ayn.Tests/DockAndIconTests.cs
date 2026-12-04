using System;
using System.Collections.Generic;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.Tools;
using Xunit;

namespace Ayn.Tests;

/// <summary>A module-list change reaches every listener, even when one of them throws.</summary>
public class ToolEventDispatchTests
{
    [Fact]
    public void AFailingListener_DoesNotStopTheOthers()
    {
        var called = new List<string>();
        var errors = new List<Exception>();
        EventHandler handler = (_, _) => throw new InvalidOperationException("boom");
        handler += (_, _) => called.Add("dock");
        handler += (_, _) => called.Add("modules");

        ToolEventDispatch.InvokeEach(handler, this, errors.Add);

        Assert.Equal(new[] { "dock", "modules" }, called);
        Assert.Single(errors);
        Assert.IsType<InvalidOperationException>(errors[0]);
    }

    [Fact]
    public void NoListeners_IsANoOp()
    {
        var errors = new List<Exception>();
        ToolEventDispatch.InvokeEach(null, this, errors.Add);
        Assert.Empty(errors);
    }

    [Fact]
    public void AllListeners_RunInOrder_WhenNoneThrow()
    {
        var called = new List<int>();
        EventHandler handler = (_, _) => called.Add(1);
        handler += (_, _) => called.Add(2);
        ToolEventDispatch.InvokeEach(handler, this, _ => { });
        Assert.Equal(new[] { 1, 2 }, called);
    }
}

/// <summary>Every icon name the dock and the Modules page ask for exists in the icon font.</summary>
public class IconNameTests
{
    [Theory]
    [InlineData("qr_code")]
    [InlineData("emoji")]
    [InlineData("code")]
    [InlineData("bot")]
    [InlineData("globe")]
    [InlineData("document_arrow_right")]
    [InlineData("pause")]
    [InlineData("checkbox_checked")]
    [InlineData("weather_moon")]
    [InlineData("calendar_ltr")]
    [InlineData("chat")]
    [InlineData("slide_text")]
    public void IconName_ExistsInTheFont(string name)
    {
        Assert.True(FluentIcons.Has(name), "Missing icon: " + name);
    }

    [Fact]
    public void QrAndEmoji_HaveGeometry()
    {
        Assert.NotNull(FluentIcons.GetGeometry("qr_code", filled: true));
        Assert.NotNull(FluentIcons.GetGeometry("emoji", filled: true));
    }
}
