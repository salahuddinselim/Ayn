using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Tools;
using WindowsBuddy.Tools.Personal;
using Xunit;

namespace Ayn.Tests;

/// <summary>Layout faults seen while filming 1.1.2: overlapping, unpadded and unthemed buttons, and a Wi-Fi name on show.</summary>
public class PanelPolishTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void ActionButton_KeepsItsPaddingAroundTheLabel()
    {
        StaTestThread.Run(() =>
        {
            var button = (Button)typeof(BreaksTool).GetMethod("ActionButton", Any).Invoke(null, new object[] { "Skip Break", (Action)(() => { }), false });
            button.HorizontalAlignment = HorizontalAlignment.Left;
            Layout(button, 300, 40);
            var label = Find<TextBlock>(button).Single();
            double left = label.TranslatePoint(new Point(0, 0), button).X;
            double right = button.ActualWidth - left - label.ActualWidth;
            Assert.True(left >= 14 && right >= 14, $"padding is {left:0.#} / {right:0.#}, expected at least 14");
        });
    }

    [Fact]
    public void SalatNextDay_WhenDisabled_UsesTheThemeNotTheWindowsDefault()
    {
        StaTestThread.Run(() =>
        {
            ThemeTokens.Apply(ThemeIdRules.PureBlack, animate: false);
            var tool = new SalatTool();
            var view = (FrameworkElement)tool.CreateView();
            tool.OnActivated();
            Layout(view, 620, 470);
            var next = Find<Button>(view).Single(b => (b.Content as string)?.StartsWith("Next day") == true);
            Assert.False(next.IsEnabled);
            var fill = ((SolidColorBrush)Find<Border>(next).First().Background).Color;
            Assert.Equal(ThemeTokens.Target(ThemeTokens.Surface3), fill);
        });
    }

    [Fact]
    public void WaterCard_ButtonsDoNotOverlap()
    {
        StaTestThread.Run(() =>
        {
            var card = new HomeWidgetCard("water");
            card.Refresh();
            Layout(card, 236, 115); // the size of one Home grid slot
            var boxes = Find<Button>(card).Where(b => b.Content is not null && b.IsVisibleForLayout())
                .Select(b => (Name: Label(b), Box: b.TransformToAncestor(card).TransformBounds(new Rect(b.RenderSize))))
                .Where(b => b.Name is "-250" or "+250").ToList();
            Assert.Equal(2, boxes.Count);
            var minus = boxes.Single(b => b.Name == "-250").Box;
            var plus = boxes.Single(b => b.Name == "+250").Box;
            Assert.True(minus.Right + 4 <= plus.Left, $"-250 ends at {minus.Right:0.#}, +250 starts at {plus.Left:0.#}");
        });
    }

    [Fact]
    public void QrTool_DoesNotShowASavedNetworkUntilTheUserPicksOne()
    {
        StaTestThread.Run(() =>
        {
            var tool = new QrWifiTool();
            tool.CreateView();
            typeof(QrWifiTool).GetMethod("ShowProfiles", Any).Invoke(tool, new object[] { new[] { "Home Network", "Office" } });
            var box = (ComboBox)typeof(QrWifiTool).GetField("_profiles", Any).GetValue(tool);
            Assert.Equal(QrWifiTool.ChooseNetwork, box.SelectedItem);
            Assert.Equal(new object[] { QrWifiTool.ChooseNetwork, "Home Network", "Office" }, box.Items.Cast<object>());
        });
    }

    private static void Layout(FrameworkElement e, double w, double h)
    {
        e.Measure(new Size(w, h));
        e.Arrange(new Rect(0, 0, w, h));
        e.UpdateLayout();
    }

    private static string Label(Button b) => b.Content as string ?? (b.Content as TextBlock)?.Text;

    private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var deeper in Find<T>(child)) yield return deeper;
        }
    }
}

internal static class LayoutVisibility
{
    /// <summary>IsVisible is false without a window, so check only the element's own setting.</summary>
    public static bool IsVisibleForLayout(this UIElement e) => e.Visibility == Visibility.Visible;
}
