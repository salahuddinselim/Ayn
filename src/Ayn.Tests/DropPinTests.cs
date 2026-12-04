using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using WindowsBuddy.Tools.Drop;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// The Drop PIN stays visible after the phone scans the QR code, with a reminder to keep it. Before, the connected
/// screen replaced the QR panel and the PIN disappeared.
/// </summary>
public class DropPinTests
{
    // A 1x1 PNG, enough for the QR image decoder.
    private const string TinyPngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

    [Theory]
    [InlineData("4821", "4 8 2 1")]
    [InlineData(" 0 7 ", "0 7")]
    [InlineData("", "")]
    public void Spaced_ShowsEachDigitSeparately(string pin, string expected)
    {
        Assert.Equal(expected, DropPinDisplay.Spaced(pin));
    }

    [Fact]
    public void ShouldShow_OnlyWhenAPinIsSet()
    {
        Assert.True(DropPinDisplay.ShouldShow("4821"));
        Assert.False(DropPinDisplay.ShouldShow(""));
        Assert.False(DropPinDisplay.ShouldShow(null));
    }

    [Fact]
    public void Reminder_TellsTheUserToRememberThePin()
    {
        Assert.Contains("Remember this PIN", DropPinDisplay.Reminder);
        Assert.Contains("phone needs it", DropPinDisplay.Reminder);
    }

    [Fact]
    public void AfterThePhoneConnects_ThePinAndReminderStillShow()
    {
        RunSta(() =>
        {
            var tool = new DropTool();
            tool.CreateView();
            var handle = typeof(DropTool).GetMethod("Handle", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.NotNull(handle);

            handle.Invoke(tool, new object[] { "{\"kind\":\"ready\",\"qr\":\"" + TinyPngBase64 + "\",\"pin\":\"4821\",\"url\":\"http://192.168.1.5:8080/\"}" });
            handle.Invoke(tool, new object[] { "{\"kind\":\"status\",\"message\":\"Connected\"}" });

            var side = (Grid)typeof(DropTool).GetField("sideContent", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(tool);
            var texts = TextsUnder(side);
            Assert.Contains("4 8 2 1", texts);
            Assert.Contains(DropPinDisplay.Reminder, texts);
            Assert.Contains("Phone connected", texts);
        });
    }

    private static System.Collections.Generic.List<string> TextsUnder(DependencyObject root)
    {
        var found = new System.Collections.Generic.List<string>();
        void Walk(DependencyObject node)
        {
            if (node is TextBlock tb && !string.IsNullOrEmpty(tb.Text)) found.Add(tb.Text);
            int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++) Walk(System.Windows.Media.VisualTreeHelper.GetChild(node, i));
        }
        Walk(root);
        return found;
    }

    private static void RunSta(Action action) => StaTestThread.Run(action);
}
