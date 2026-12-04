using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using WindowsBuddy.Tools.Drop;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Regression tests for Settings → File share. The File share page hosts the same Drop panel as the notch tab.
/// Opening the page again (or after the panel was last shown in the notch) used to throw
/// "Specified element is already the logical child of another element", which the Settings window reports as
/// "This page couldn't be shown". These tests reproduce that layout on an STA thread, as WPF requires.
/// </summary>
public class DropFileSharePanelTests
{
    /// <summary>
    /// Runs the body on an STA thread with a dispatcher, then pumps it briefly. The Drop tool's async refresh
    /// continues on the UI context, so the test needs the same context the app has.
    /// </summary>
    private static void RunSta(Action action) => StaTestThread.Run(action);

    /// <summary>Mirrors SettingsPages.FileSharePage: the panel goes into a Viewbox inside a Border.</summary>
    private static Border HostLikeFileSharePage(UIElement panel)
    {
        return new Border
        {
            Child = new Viewbox { Stretch = System.Windows.Media.Stretch.Uniform, StretchDirection = System.Windows.Controls.StretchDirection.DownOnly, Child = panel },
        };
    }

    [Fact]
    public void FileSharePage_CanBeOpenedAgain_WhenThePreviousPageStillHoldsThePanel()
    {
        RunSta(() =>
        {
            var tool = new DropTool();
            var first = HostLikeFileSharePage(tool.CreateSettingsPanel());

            // The first page is still in the tree (for example, a cached Settings page) when the File share page is built again.
            var second = HostLikeFileSharePage(tool.CreateSettingsPanel());

            Assert.NotNull(second.Child);
            Assert.NotNull(first);
        });
    }

    [Fact]
    public void FileSharePage_CanBeOpenedAfterTheNotchTabHoldsThePanel()
    {
        RunSta(() =>
        {
            var tool = new DropTool();
            var notchHost = new Border { Child = tool.CreateView() };

            var page = HostLikeFileSharePage(tool.CreateSettingsPanel());

            Assert.NotNull(page.Child);
            Assert.Null(notchHost.Child); // the panel moved out of the notch host into the settings page
        });
    }

    [Fact]
    public void FileSharePage_CanBeBuiltAfterASendAndReceiveCycle()
    {
        RunSta(() =>
        {
            var tool = new DropTool();
            var notchHost = new Border { Child = tool.CreateView() };
            var page = HostLikeFileSharePage(tool.CreateSettingsPanel());
            tool.ReleaseSettingsPanel();
            notchHost.Child = null;

            var again = HostLikeFileSharePage(tool.CreateSettingsPanel());

            Assert.NotNull(page);
            Assert.NotNull(again.Child);
        });
    }
}
