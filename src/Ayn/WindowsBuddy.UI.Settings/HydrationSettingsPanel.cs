using WindowsBuddy.BuddyCapsule.Theme;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.Tools.Timer;

namespace WindowsBuddy.UI.Settings;

/// <summary>
/// The water card on the Breaks &amp; Meals page. It is a full-width settings panel, not the small Home card, so every
/// control has room and none is clipped. It stays in step with the hydration log while it is open.
/// </summary>
internal static class HydrationSettingsPanel
{
    public static FrameworkElement Build()
    {
        var hyd = HydrationService.Instance;

        var title = SettingsTheme.Text("Water today", 13.0, SettingsTheme.TextSecondary, FontWeights.SemiBold);
        var value = SettingsTheme.Text("", 24.0, SettingsTheme.TextPrimary, FontWeights.SemiBold);

        // Progress bar: two star columns, the first one filled by the share of the target drunk so far.
        var fillColumn = new ColumnDefinition { Width = new GridLength(0.0, GridUnitType.Star) };
        var restColumn = new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) };
        var bar = new Grid { Height = 8.0, Margin = new Thickness(0.0, 10.0, 0.0, 12.0) };
        bar.ColumnDefinitions.Add(fillColumn);
        bar.ColumnDefinitions.Add(restColumn);
        var track = new Border { Background = SettingsTheme.ControlBg, CornerRadius = new CornerRadius(4.0) };
        Grid.SetColumnSpan(track, 2);
        bar.Children.Add(track);
        var fill = new Border { Background = SettingsTheme.Accent, CornerRadius = new CornerRadius(4.0) };
        Grid.SetColumn(fill, 0);
        bar.Children.Add(fill);

        var target = new TextBox
        {
            Width = 96.0,
            Height = 28.0,
            Background = ThemeTokens.ControlFill,
            Foreground = ThemeTokens.Text,
            CaretBrush = ThemeTokens.Text,
            BorderBrush = ThemeTokens.BorderStrong,
            BorderThickness = new Thickness(1.0),
            Padding = new Thickness(6.0, 4.0, 6.0, 4.0),
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = "Daily target in ml. Save to apply, at least 250 ml.",
        };
        var status = SettingsTheme.Text("", 12.0, SettingsTheme.TextSecondary, FontWeights.Normal);

        void Render()
        {
            value.Text = hyd.TodayMl.ToString("N0", CultureInfo.CurrentCulture) + " / "
                + hyd.TargetMl.ToString("N0", CultureInfo.CurrentCulture) + " ml";
            double share = Math.Max(0.0, Math.Min(1.0, hyd.Progress));
            fillColumn.Width = new GridLength(Math.Max(0.0001, share) * 1000.0, GridUnitType.Star);
            restColumn.Width = new GridLength(Math.Max(0.0001, 1.0 - share) * 1000.0, GridUnitType.Star);
            if (!target.IsKeyboardFocusWithin)
            {
                target.Text = hyd.TargetMl.ToString(CultureInfo.InvariantCulture);
            }
        }

        var amounts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 0.0, 0.0, 12.0) };
        amounts.Children.Add(AmountButton("-250", () => hyd.Remove(HydrationService.GlassMl)));
        amounts.Children.Add(AmountButton("+250", () => hyd.Add(HydrationService.GlassMl)));
        amounts.Children.Add(AmountButton("+500", () => hyd.Add(500)));

        var saveButton = new SButton("Save", SButtonKind.Primary);
        saveButton.Click += delegate
        {
            if (!int.TryParse(target.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ml))
            {
                status.Text = "Enter the target as a whole number of ml.";
                status.Foreground = SettingsTheme.Danger;
                return;
            }
            if (ml < HydrationService.GlassMl)
            {
                status.Text = "The target must be at least 250 ml.";
                status.Foreground = SettingsTheme.Danger;
                return;
            }
            hyd.TargetMl = ml;
            status.Text = "Saved.";
            status.Foreground = SettingsTheme.TextSecondary;
            Render();
        };
        var targetRow = new StackPanel { Orientation = Orientation.Horizontal };
        targetRow.Children.Add(SettingsTheme.Text("Daily target (ml)", 12.0, SettingsTheme.TextSecondary, FontWeights.Normal));
        targetRow.Children.Add(new Border { Width = 12.0 });
        targetRow.Children.Add(target);
        targetRow.Children.Add(new Border { Width = 8.0 });
        targetRow.Children.Add(saveButton);

        var body = new StackPanel { Margin = new Thickness(16.0, 14.0, 16.0, 14.0) };
        body.Children.Add(title);
        body.Children.Add(value);
        body.Children.Add(bar);
        body.Children.Add(amounts);
        body.Children.Add(targetRow);
        body.Children.Add(new Border { Height = 8.0 });
        body.Children.Add(status);

        // Keep the readout in step with the log while the page is open, and stop listening when it closes.
        EventHandler changed = delegate { body.Dispatcher.BeginInvoke((Action)Render); };
        hyd.Changed += changed;
        body.Unloaded += delegate { hyd.Changed -= changed; };
        Render();
        return SUI.Group(body);
    }

    private static SButton AmountButton(string text, Action onClick)
    {
        var button = new SButton(text, SButtonKind.Secondary) { Margin = new Thickness(0.0, 0.0, 8.0, 0.0) };
        button.Click += delegate { onClick(); };
        return button;
    }
}
