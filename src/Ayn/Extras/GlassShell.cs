using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Extras;

namespace WindowsBuddy.Tools.Personal;

public static class GlassShell
{
    private static readonly List<System.WeakReference<Window>> Windows = [];
    private static readonly SolidColorBrush Fill = new(Colors.Transparent);
    private static readonly SolidColorBrush Edge = new(Colors.Transparent);

    public static void Apply(Window window, Panel root)
    {
        if (window == null || root == null) return;
        const string tag = "ayn-glass-overlay";
        foreach (var child in root.Children)
            if (child is FrameworkElement fe && fe.Tag as string == tag) return;

        var overlay = new Border
        {
            Tag = tag,
            Margin = new Thickness(6),
            CornerRadius = new CornerRadius(36),
            IsHitTestVisible = false,
            Background = Fill,
            BorderBrush = Edge,
            BorderThickness = new Thickness(1)
        };
        // Frost is a background layer: inserted first so it paints behind every control.
        // (It used to sit at Z-index 90, washing out sidebar labels and cards.)
        root.Children.Insert(0, overlay);
        Windows.Add(new System.WeakReference<Window>(window));
        RefreshAll();
    }

    public static void RefreshAll()
    {
        // The frame frost and edge use the theme's own strength. The Glass appearance and its Glass studio sliders
        // were removed, so there is no per-user multiplier any more.
        var source = ThemeTokens.Target(ThemeTokens.GlassFill);
        var edge = ThemeTokens.Target(ThemeTokens.GlassEdge);
        Fill.Color = source;
        Edge.Color = edge;

        for (var i = Windows.Count - 1; i >= 0; i--)
            if (!Windows[i].TryGetTarget(out _)) Windows.RemoveAt(i);
    }
}
