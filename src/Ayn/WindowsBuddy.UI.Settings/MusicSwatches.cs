using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.BuddyCapsule.UI;

namespace WindowsBuddy.UI.Settings;

internal sealed class MusicSwatches : SSwatchPalette
{
	private readonly NotchConfig _cfg;

	public MusicSwatches(NotchConfig cfg)
	{
		_cfg = cfg;
		SSettingBinding.Attach(this, Refresh);
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.0),
			EndPoint = new Point(1.0, 1.0)
		};
		// Strict monochrome stops only. The rainbow presets are no longer offered.
		Add("White", Brushes.White, "White");
		Add("Silver", new SolidColorBrush(SettingsTheme.Hex("#C0C0C0")), "Silver");
		Add("Graphite", new SolidColorBrush(SettingsTheme.Hex("#3A3A3A")), "Graphite");
		Add("Pure Black", new SolidColorBrush(SettingsTheme.Hex("#000000")), "Pure Black");
		Add("Album Monochrome", new SolidColorBrush(SettingsTheme.Hex("#8A8A8A")), "Album Monochrome: the album's main color in grey");
		CustomButton.Click += delegate
		{
			OpenPicker(CustomButton);
		};
		Refresh();
	}

	private void Add(string key, Brush fill, string tip)
	{
		AddPreset(key, fill, tip, delegate
		{
			_cfg.MusicColor = key;
			Refresh();
		});
	}

	private void Refresh()
	{
		string musicColor = _cfg.MusicColor;
		ShowSelection(musicColor, _cfg.MusicCustomColor);
	}

	private void OpenPicker(UIElement anchor)
	{
		string initialKey = _cfg.MusicColor;
		Color initialColor;
		try
		{
			initialColor = (Color)ColorConverter.ConvertFromString(_cfg.MusicCustomColor);
		}
		catch
		{
			initialColor = Colors.White;
		}
		BuddyCustomColorPickerWindow buddyCustomColorPickerWindow = new BuddyCustomColorPickerWindow(initialColor, delegate(Color color, string hex)
		{
			_cfg.SetCustomMusicColor(hex);
			Refresh();
		}, delegate
		{
		}, delegate
		{
			_cfg.MusicColor = initialKey;
			Refresh();
		});
		buddyCustomColorPickerWindow.Owner = Window.GetWindow(this);
		buddyCustomColorPickerWindow.PositionBelow(anchor);
		buddyCustomColorPickerWindow.ShowDialog();
	}
}
