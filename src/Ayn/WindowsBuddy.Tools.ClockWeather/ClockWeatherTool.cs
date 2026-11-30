using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Extras;

namespace WindowsBuddy.Tools.ClockWeather;

/// <summary>
/// One dock entry and one page for time and weather. A segmented pill switches between the two.
/// The Clock segment uses the dedicated card layout; the Weather segment keeps the full weather view.
/// </summary>
public enum ClockWeatherMode { Both, Clock, Weather }

public sealed class ClockWeatherTool : IBuddyTool, IHeaderSubtitle
{
	private readonly ClockWeatherMode _mode;

	public ClockWeatherTool(ClockWeatherMode mode = ClockWeatherMode.Both)
	{
		_mode = mode;
		_showWeather = mode == ClockWeatherMode.Weather;
	}
	private readonly WindowsBuddy.Tools.Clock.ClockTool _clock = new();
	private readonly WindowsBuddy.Tools.Weather.WeatherTool _weather = new();

	private bool _showWeather;
	private bool _showClockSettings;
	private UIElement _clockView;
	private UIElement _legacyClockView;
	private UIElement _weatherView;
	private ClockCardsView _clockCards;
	private ContentControl _host;
	private Border _clockSegment;
	private Border _weatherSegment;
	private FrameworkElement _clockHeaderActions;
	private FrameworkElement _weatherHeaderActions;

	public string Id => _mode == ClockWeatherMode.Weather ? "weather" : "clock";

	public string DisplayName => _mode switch { ClockWeatherMode.Weather => "Weather", ClockWeatherMode.Clock => "Clock", _ => "Clock & Weather" };

	public ToolCategory Category => _clock.Category;

	public bool IsEnabled
	{
		get => _clock.IsEnabled;
		set
		{
			_clock.IsEnabled = value;
			_weather.IsEnabled = value;
		}
	}

	public int OrderIndex
	{
		get => _clock.OrderIndex;
		set => _clock.OrderIndex = value;
	}

	public bool HasCollapsedBadge => _clock.HasCollapsedBadge;

	// The clock works offline; weather fetches its own data and handles being offline itself.
	public bool RequiresNetwork => false;

	public bool IsInitialized => _clock.IsInitialized && _weather.IsInitialized;

	public ToolState State => ActiveChild.State;

	public double DesiredWidth => 752.0;

	public double DesiredHeight => 470.0;

	public string HeaderSubtitle => _showWeather ? "Weather" : "Clock";

	public event EventHandler HeaderSubtitleChanged;

	private IBuddyTool ActiveChild => _showWeather ? (IBuddyTool)_weather : _clock;

	public CollapsedBadgeData GetCollapsedBadge() => ActiveChild.GetCollapsedBadge();

	public UIElement CreateIcon(double size, Brush stroke) => _mode == ClockWeatherMode.Weather ? _weather.CreateIcon(size, stroke) : _clock.CreateIcon(size, stroke);

	public UIElement GetHeaderActions()
	{
		if (_showWeather)
		{
			return _weatherHeaderActions ??= BuildWeatherHeaderActions();
		}
		return _clockHeaderActions ??= BuildClockHeaderActions();
	}

	public void Initialize()
	{
		_clock.Initialize();
		_weather.Initialize();
	}

	public void Shutdown()
	{
		_clock.Shutdown();
		_weather.Shutdown();
		_clockCards?.Dispose();
		_clockCards = null;
	}

	public void OnActivated() => ActiveChild.OnActivated();

	public void OnDeactivated() => ActiveChild.OnDeactivated();

	public UIElement CreateView()
	{
		_clockCards ??= new ClockCardsView();
		_clockView ??= _clockCards.View;
		_weatherView ??= _weather.CreateView();

		var switchPill = BuildSwitch();
		var bar = new Grid { Margin = new Thickness(0, 8, 0, 10) };
		bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		Grid.SetColumn(switchPill, 1);
		if (_mode == ClockWeatherMode.Both) bar.Children.Add(switchPill);
		var location = BuildLocationBadge();
		Grid.SetColumn(location, 2);
		location.HorizontalAlignment = HorizontalAlignment.Right;
		location.Margin = new Thickness(0, 0, 18, 0);
		bar.Children.Add(location);

		_host = new ContentControl();
		var root = new DockPanel { LastChildFill = true };
		DockPanel.SetDock(bar, System.Windows.Controls.Dock.Top);
		root.Children.Add(bar);
		root.Children.Add(_host);
		ShowActive();
		return root;
	}

	private UIElement BuildSwitch()
	{
		var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
		_clockSegment = Segment("Clock", () => Select(weather: false));
		_weatherSegment = Segment("Weather", () => Select(weather: true));
		_clockSegment.Margin = new Thickness(0, 0, 8, 0);
		row.Children.Add(_clockSegment);
		row.Children.Add(_weatherSegment);
		Paint();
		return row;
	}

	private static Border Segment(string label, System.Action onClick)
	{
		var segment = new Border
		{
			CornerRadius = new CornerRadius(10),
			BorderBrush = ThemeTokens.Border,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(18, 6, 18, 6),
			Cursor = Cursors.Hand,
			Child = new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }
		};
		segment.MouseLeftButtonUp += (_, _) => onClick();
		return segment;
	}

	private void Select(bool weather)
	{
		if (_showWeather == weather) return;
		ActiveChild.OnDeactivated();
		_showWeather = weather;
		ShowActive();
		ActiveChild.OnActivated();
		HeaderSubtitleChanged?.Invoke(this, EventArgs.Empty);
	}

	private void ShowActive()
	{
		if (_host == null) return;
		if (_showWeather)
		{
			_host.Content = _weatherView;
		}
		else if (_showClockSettings)
		{
			_legacyClockView ??= _clock.CreateView();
			_host.Content = _legacyClockView;
		}
		else
		{
			_host.Content = _clockView;
		}
		Paint();
	}

	private void Paint()
	{
		Style(_clockSegment, selected: !_showWeather);
		Style(_weatherSegment, selected: _showWeather);
	}

	private static void Style(Border segment, bool selected)
	{
		if (segment == null) return;
		segment.Background = selected ? ThemeTokens.Accent : ThemeTokens.ControlFill;
		if (segment.Child is TextBlock text)
		{
			text.Foreground = selected ? ThemeTokens.AccentFg : ThemeTokens.Text2;
		}
	}

	private FrameworkElement BuildClockHeaderActions()
	{
		Border gear = new Border
		{
			Width = 28.0,
			Height = 28.0,
			CornerRadius = new CornerRadius(14.0),
			Background = ThemeTokens.ControlFill,
			Cursor = Cursors.Hand,
			ToolTip = "Clock settings",
			Child = FluentIcons.Create("settings", 15.0, ThemeTokens.Text2, filled: false)
		};
		((FrameworkElement)gear.Child).HorizontalAlignment = HorizontalAlignment.Center;
		((FrameworkElement)gear.Child).VerticalAlignment = VerticalAlignment.Center;
		gear.MouseLeftButtonUp += (_, _) =>
		{
			_showClockSettings = !_showClockSettings;
			gear.ToolTip = _showClockSettings ? "Back to clock cards" : "Clock settings";
			ShowActive();
			HeaderSubtitleChanged?.Invoke(this, EventArgs.Empty);
		};
		return gear;
	}

	private FrameworkElement BuildLocationBadge()
	{
		AynExtrasConfig config = AynExtrasService.Instance.Config;
		var text = new TextBlock
		{
			Text = config.City + ", " + config.Country,
			FontSize = 12.0,
			FontWeight = FontWeights.Medium,
			Foreground = ThemeTokens.Text2,
			VerticalAlignment = VerticalAlignment.Center,
			MaxWidth = 220.0,
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		return new Border
		{
			Background = ThemeTokens.ControlFill,
			BorderBrush = ThemeTokens.Border,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = text
		};
	}

	private FrameworkElement BuildWeatherHeaderActions()
	{
		var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		AynExtrasConfig config = AynExtrasService.Instance.Config;
		TextBlock locationText = new TextBlock
		{
			Text = config.City + ", " + config.Country,
			FontSize = 12.0,
			FontWeight = FontWeights.Medium,
			Foreground = ThemeTokens.Text2,
			VerticalAlignment = VerticalAlignment.Center,
			MaxWidth = 170.0,
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		Border locationBadge = new Border
		{
			Background = ThemeTokens.ControlFill,
			BorderBrush = ThemeTokens.Border,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = locationText
		};
		FrameworkElement weatherActions = (FrameworkElement)_weather.GetHeaderActions();
		if (weatherActions != null)
		{
			weatherActions.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
			row.Children.Add(weatherActions);
		}
		return row;
	}
}
