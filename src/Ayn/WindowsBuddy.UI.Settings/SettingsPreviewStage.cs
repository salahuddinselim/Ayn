using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.UI.Settings;

internal static class SettingsPreviewStage
{
	internal static readonly SolidColorBrush Background;

	internal static readonly SolidColorBrush AppSurface;

	static SettingsPreviewStage()
	{
		Background = new SolidColorBrush();
		AppSurface = new SolidColorBrush();
		Refresh();
		ThemeTokens.Subscribe(Background, delegate
		{
			Refresh();
		});
	}

	private static void Refresh()
	{
		string id = ThemeTokens.Current.Id;
		Background.Color = SettingsTheme.Hex(id switch
		{
			"Vivid" => "#141B28", 
			"EmberDark" => "#211C18", 
			"Silver" => "#EDEDF0", 
			_ => "#151517", 
		});
		AppSurface.Color = SettingsTheme.Hex(id switch
		{
			"Vivid" => "#222F44", 
			"EmberDark" => "#30251E", 
			"Silver" => "#FFFFFF", 
			_ => "#232326", 
		});
	}
}
