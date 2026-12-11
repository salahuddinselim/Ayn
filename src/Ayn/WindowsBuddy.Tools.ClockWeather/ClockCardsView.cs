using System;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WindowsBuddy.BuddyCapsule.Core;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.BuddyCapsule.UI;
using WindowsBuddy.Extras;

namespace WindowsBuddy.Tools.ClockWeather;

/// <summary>
/// The Clock segment of the combined Clock &amp; Weather tool: a live hero clock,
/// world clocks and an in-memory focus/break timer. All colours come from ThemeTokens.
/// </summary>
internal sealed class ClockCardsView : IDisposable
{
	private sealed class WorldRow
	{
		public TimeZoneInfo Zone;
		public TextBlock Name;
		public TextBlock Time;
		public TextBlock Offset;
	}

	private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

	private readonly DispatcherTimer _timer;
	private readonly TextBlock _clock;
	private readonly TextBlock _date;
	private readonly TextBlock _prayer;
	private TextBlock _focusRemaining;
	private TextBlock _focusMode;
	private readonly WorldRow[] _worldRows = new WorldRow[4];
	private readonly Border[] _durationButtons = new Border[4];

	private int _ticks;
	private int _focusTotalSeconds = 25 * 60;
	private int _focusRemainingSeconds = 25 * 60;
	private bool _focusRunning;
	private string _focusModeLabel = "Pomodoro";
	private bool _disposed;

	public UIElement View { get; }

	public ClockCardsView()
	{
		// Fills the space the notch gives it (the dock sits over the bottom), so the lower cards are never hidden.
		var root = new Grid
		{
			Width = 728.0,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Stretch,
			Margin = new Thickness(0, 0, 0, 10),
			Tag = "NoOuterScroll"
		};
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14.0) });
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });

		_clock = Tabular("", 32.0, ThemeTokens.Text, FontWeights.SemiBold);
		_date = Tabular("", 14.0, ThemeTokens.Text2, FontWeights.Medium);
		_prayer = Tabular("", 12.0, ThemeTokens.Accent, FontWeights.Medium);
		UIElement heroContent = BuildHero();
		Border hero = Card(heroContent);
		root.Children.Add(hero);

		Grid bottom = new Grid();
		bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14.0) });
		bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		UIElement worldCard = Card(BuildWorldCard());
		UIElement focusCard = Card(BuildFocusCard());
		Grid.SetColumn(worldCard, 0);
		Grid.SetColumn(focusCard, 2);
		bottom.Children.Add(worldCard);
		bottom.Children.Add(focusCard);
		Grid.SetRow(bottom, 2);
		root.Children.Add(bottom);

		// The cards scroll if the notch is short, so the lower cards (world clocks, focus) are always reachable above the dock.
		View = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Content = root
		};
		_timer = new DispatcherTimer(DispatcherPriority.Normal)
		{
			Interval = TimeSpan.FromSeconds(1.0)
		};
		_timer.Tick += OnTick;
		_timer.Start();
		OnTick(null, EventArgs.Empty);
	}

	private UIElement BuildHero()
	{
		var stack = new StackPanel();
		stack.Children.Add(_clock);
		_date.Margin = new Thickness(0.0, 0.0, 0.0, 0.0);
		// Date and prayer pill share one line, so the hero stays short enough for the cards to fit above the dock.
		var dateLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 2.0, 0.0, 0.0) };
		dateLine.Children.Add(_date);
		Border pill = new Border
		{
			Background = ThemeTokens.ControlFill,
			BorderBrush = ThemeTokens.Border,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(12.0, 5.0, 12.0, 5.0),
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(12.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = _prayer
		};
		dateLine.Children.Add(pill);
		stack.Children.Add(dateLine);
		return stack;
	}

	private UIElement BuildWorldCard()
	{
		var grid = new Grid();
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		for (int i = 0; i < 4; i++)
		{
			grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		}
		grid.Children.Add(Label("World clocks"));

		string[] ids = { "Bangladesh Standard Time", "UTC", "GMT Standard Time", "Eastern Standard Time" };
		string[] names = { "Dhaka (Local)", "UTC", "London", "New York" };
		for (int i = 0; i < ids.Length; i++)
		{
			TimeZoneInfo zone = ResolveZone(ids[i]);
			WorldRow row = new WorldRow
			{
				Zone = zone,
				Name = Label(names[i]),
				Time = Tabular("", 14.0, ThemeTokens.Text, FontWeights.SemiBold),
				Offset = Label("", 10.5)
			};
			row.Time.HorizontalAlignment = HorizontalAlignment.Right;
			row.Offset.HorizontalAlignment = HorizontalAlignment.Right;
			row.Name.HorizontalAlignment = HorizontalAlignment.Left;
			row.Time.VerticalAlignment = VerticalAlignment.Center;
			row.Name.VerticalAlignment = VerticalAlignment.Center;
			row.Offset.VerticalAlignment = VerticalAlignment.Center;

			var cell = new Grid();
			cell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
			cell.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			// City on the left; time with its UTC offset underneath on the right, so the two never overlap.
			var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
			left.Children.Add(row.Name);
			cell.Children.Add(left);
			var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
			right.Children.Add(row.Time);
			right.Children.Add(row.Offset);
			Grid.SetColumn(right, 1);
			cell.Children.Add(right);
			Grid.SetRow(cell, i + 2);
			grid.Children.Add(cell);
			_worldRows[i] = row;
		}
		return grid;
	}

	private UIElement BuildFocusCard()
	{
		var grid = new Grid();
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		grid.Children.Add(Label("Focus & break"));

		var options = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 8.0, 0.0, 0.0) };
		string[] optionLabels = { "25 min", "50 min", "60 min", "90 min" };
		int[] optionSeconds = { 25 * 60, 50 * 60, 60 * 60, 90 * 60 };
		string[] optionModes = { "Pomodoro", "Pomodoro", "Sitting break", "Sitting break" };
		for (int i = 0; i < optionLabels.Length; i++)
		{
			int index = i;
			Border button = Option(optionLabels[i], () => SelectDuration(optionSeconds[index], optionModes[index]));
			button.Margin = new Thickness(i == 0 ? 0.0 : 8.0, 0.0, 0.0, 0.0);
			options.Children.Add(button);
			_durationButtons[i] = button;
		}
		Grid.SetRow(options, 1);
		grid.Children.Add(options);

		_focusMode = Label("Pomodoro", 12.0);
		_focusRemaining = Tabular("25:00", 34.0, ThemeTokens.Text, FontWeights.SemiBold);
		_focusRemaining.HorizontalAlignment = HorizontalAlignment.Left;
		_focusRemaining.VerticalAlignment = VerticalAlignment.Center;
		var timerStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		timerStack.Children.Add(_focusMode);
		timerStack.Children.Add(_focusRemaining);
		Grid.SetRow(timerStack, 2);
		grid.Children.Add(timerStack);

		var buttons = new StackPanel { Orientation = Orientation.Horizontal };
		buttons.Children.Add(ActionButton("Start", StartFocus));
		Border pause = ActionButton("Pause", PauseFocus);
		pause.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		buttons.Children.Add(pause);
		Border reset = ActionButton("Reset", ResetFocus);
		reset.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		buttons.Children.Add(reset);
		Grid.SetRow(buttons, 3);
		grid.Children.Add(buttons);
		return grid;
	}

	private void SelectDuration(int seconds, string mode)
	{
		_focusTotalSeconds = seconds;
		_focusRemainingSeconds = seconds;
		_focusRunning = false;
		_focusModeLabel = mode;
		UpdateFocus();
	}

	private void StartFocus()
	{
		if (_focusRemainingSeconds <= 0)
		{
			_focusRemainingSeconds = _focusTotalSeconds;
		}
		_focusRunning = true;
		UpdateFocus();
	}

	private void PauseFocus()
	{
		_focusRunning = false;
		UpdateFocus();
	}

	private void ResetFocus()
	{
		_focusRunning = false;
		_focusRemainingSeconds = _focusTotalSeconds;
		UpdateFocus();
	}

	private void OnTick(object sender, EventArgs e)
	{
		if (_disposed)
		{
			return;
		}
		DateTime now = DateTime.Now;
		Set(_clock, now.ToString("HH:mm:ss", Invariant));
		Set(_date, now.ToString("dddd, MMMM d, yyyy", Invariant));
		if (_ticks % 30 == 0)
		{
			UpdatePrayer(now);
		}
		UpdateWorld(now);
		if (_focusRunning)
		{
			_focusRemainingSeconds--;
			if (_focusRemainingSeconds <= 0)
			{
				_focusRemainingSeconds = 0;
				_focusRunning = false;
				string title = _focusModeLabel + " complete";
				CapsuleWindow.ShowToast(title, "Time to take a break.", null, WindowsBuddy.BuddyCapsule.Activity.ActivityType.BreakReminder, "clock");
				NotchStatus.Pulse(ThemeTokens.Target(ThemeTokens.Success));
			}
		}
		UpdateFocus();
		_ticks++;
	}

	private void UpdatePrayer(DateTime now)
	{
		AynPrayerTime next = null;
		foreach (AynPrayerTime prayer in AynExtrasService.Instance.TodayPrayers())
		{
			if (string.Equals(prayer.Name, "Sunrise", StringComparison.OrdinalIgnoreCase) || prayer.Time <= now)
			{
				continue;
			}
			next = prayer;
			break;
		}
		if (next == null)
		{
			AynPrayerTime fajrTomorrow = AynExtrasService.Instance.TomorrowPrayers()
				.FirstOrDefault(p => string.Equals(p.Name, "Fajr", StringComparison.OrdinalIgnoreCase));
			Set(_prayer, fajrTomorrow == null ? "No more prayers today" : AynSalatService.FajrTomorrowText(now, fajrTomorrow.Time));
			return;
		}
		int minutes = Math.Max(1, (int)Math.Ceiling((next.Time - now).TotalMinutes));
		Set(_prayer, next.DisplayName + " in " + minutes.ToString(Invariant) + "m");
	}

	private void UpdateWorld(DateTime now)
	{
		for (int i = 0; i < _worldRows.Length; i++)
		{
			WorldRow row = _worldRows[i];
			TimeSpan offset = row.Zone.GetUtcOffset(now);
			int hours = (int)offset.TotalHours;
			string sign = hours < 0 ? "-" : "+";
			string offsetText = "UTC" + sign + Math.Abs(hours).ToString(Invariant);
			if (offset.Minutes != 0)
			{
				offsetText += ":" + Math.Abs(offset.Minutes).ToString("00", Invariant);
			}
			Set(row.Offset, offsetText);
			DateTime local = TimeZoneInfo.ConvertTime(now, row.Zone);
			Set(row.Time, local.ToString("h:mm tt", Invariant));
		}
	}

	private void UpdateFocus()
	{
		Set(_focusMode, _focusModeLabel + (_focusRunning ? " · running" : string.Empty));
		int seconds = Math.Max(0, _focusRemainingSeconds);
		Set(_focusRemaining, (seconds / 60).ToString("00", Invariant) + ":" + (seconds % 60).ToString("00", Invariant));
		for (int i = 0; i < _durationButtons.Length; i++)
		{
			Border button = _durationButtons[i];
			bool selected = i switch
			{
				0 => _focusTotalSeconds == 25 * 60 && _focusModeLabel == "Pomodoro",
				1 => _focusTotalSeconds == 50 * 60 && _focusModeLabel == "Pomodoro",
				2 => _focusTotalSeconds == 60 * 60 && _focusModeLabel == "Sitting break",
				_ => _focusTotalSeconds == 90 * 60 && _focusModeLabel == "Sitting break",
			};
			button.Background = selected ? ThemeTokens.Accent : ThemeTokens.ControlFill;
			if (button.Child is TextBlock text)
			{
				text.Foreground = selected ? ThemeTokens.AccentFg : ThemeTokens.Text2;
			}
		}
	}

	private static TimeZoneInfo ResolveZone(string id)
	{
		try
		{
			return TimeZoneInfo.FindSystemTimeZoneById(id);
		}
		catch
		{
			return TimeZoneInfo.Utc;
		}
	}

	private static Border Card(UIElement child)
	{
		return new Border
		{
			Background = ThemeTokens.Surface2,
			BorderBrush = ThemeTokens.Border,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(16.0),
			Padding = new Thickness(18.0, 10.0, 18.0, 10.0),
			Child = child
		};
	}

	private static TextBlock Label(string text, double size = 13.0)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = size,
			FontWeight = FontWeights.SemiBold,
			Foreground = ThemeTokens.Text2,
			FontFamily = BuddyTheme.Font,
			VerticalAlignment = VerticalAlignment.Center
		};
	}

	private static TextBlock Tabular(string text, double size, Brush ink, FontWeight weight)
	{
		TextBlock block = new TextBlock
		{
			Text = text,
			FontSize = size,
			FontWeight = weight,
			Foreground = ink,
			FontFamily = BuddyTheme.Font,
			VerticalAlignment = VerticalAlignment.Center
		};
		Typography.SetNumeralAlignment(block, FontNumeralAlignment.Tabular);
		return block;
	}

	private static Border Option(string label, Action click)
	{
		Border button = new Border
		{
			Background = ThemeTokens.ControlFill,
			BorderBrush = ThemeTokens.Border,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(12.0),
			Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
			Cursor = Cursors.Hand,
			VerticalAlignment = VerticalAlignment.Center,
			Child = new TextBlock
			{
				Text = label,
				FontSize = 12.0,
				Foreground = ThemeTokens.Text2,
				FontFamily = BuddyTheme.Font,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		button.MouseLeftButtonUp += (_, _) => click();
		return button;
	}

	private static Border ActionButton(string label, Action click)
	{
		Border button = new Border
		{
			Background = ThemeTokens.ControlFill,
			BorderBrush = ThemeTokens.Border,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(12.0),
			Padding = new Thickness(14.0, 5.0, 14.0, 5.0),
			Cursor = Cursors.Hand,
			VerticalAlignment = VerticalAlignment.Center,
			Child = new TextBlock
			{
				Text = label,
				FontSize = 12.0,
				Foreground = ThemeTokens.Text,
				FontFamily = BuddyTheme.Font,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		button.MouseLeftButtonUp += (_, _) => click();
		return button;
	}

	private static void Set(TextBlock block, string text)
	{
		if (block.Text != text)
		{
			block.Text = text;
		}
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		_timer.Stop();
		_timer.Tick -= OnTick;
	}
}
