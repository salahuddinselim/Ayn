using WindowsBuddy.BuddyCapsule.Theme;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.Services;

namespace WindowsBuddy.UI.Settings;

/// <summary>
/// The two inputs behind the System tab's electricity usage: the average load while on AC power, and the unit price per
/// kWh. Values are saved on Enter or when the box loses focus. A value that is not a number is put back as it was.
/// </summary>
internal static class ElectricitySettings
{
    public static UIElement Build()
    {
        var store = PowerUsageStore.Instance;
        var settings = store.Settings;

        var watts = InputBox(settings.AverageWatts.ToString("0", CultureInfo.InvariantCulture), text =>
        {
            if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return null;
            store.Settings = PowerSettings.Clamped(value, store.Settings.PricePerKwh);
            return store.Settings.AverageWatts.ToString("0", CultureInfo.InvariantCulture);
        });

        var price = InputBox(settings.PricePerKwh.ToString("0.00", CultureInfo.InvariantCulture), text =>
        {
            if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return null;
            store.Settings = PowerSettings.Clamped(store.Settings.AverageWatts, value);
            return store.Settings.PricePerKwh.ToString("0.00", CultureInfo.InvariantCulture);
        });

        return SUI.Group(
            SUI.Row("Average load (watts)", "Used to estimate electricity while on AC power. Between 10 and 2000.", watts),
            SUI.Row("Unit price (Tk per kWh)", "Your electricity price. The System tab shows the cost once this is set. Leave 0 to hide the cost.", price));
    }

    /// <summary>
    /// A small input. <paramref name="save"/> returns the value to show after saving, or null when the text is not valid,
    /// in which case the box is put back to the last saved value.
    /// </summary>
    private static TextBox InputBox(string initial, System.Func<string, string> save)
    {
        var box = new TextBox
        {
            Width = 96.0,
            Height = 28.0,
            Text = initial,
            Background = ThemeTokens.ControlFill,
            Foreground = ThemeTokens.Text,
            CaretBrush = ThemeTokens.Text,
            BorderBrush = ThemeTokens.BorderStrong,
            BorderThickness = new Thickness(1.0),
            Padding = new Thickness(6.0, 4.0, 6.0, 4.0),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        void Commit()
        {
            var shown = save(box.Text);
            box.Text = shown ?? initial;
        }
        box.KeyDown += (s, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                Commit();
                e.Handled = true;
            }
        };
        box.LostFocus += (s, e) => Commit();
        return box;
    }
}
