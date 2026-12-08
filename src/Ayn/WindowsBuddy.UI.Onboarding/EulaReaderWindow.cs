using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.BuddyCapsule.UI;
using WindowsBuddy.Core;
using WindowsBuddy.Services;
using WindowsBuddy.UI.Settings;

namespace WindowsBuddy.UI.Onboarding;

internal sealed class EulaReaderWindow : Window
{
	public const double W = 680.0;

	public const double H = 640.0;

	private readonly ScrollViewer _scroll;

	private Border _shell;

	private static readonly System.Collections.Generic.HashSet<Window> OpenIn = new System.Collections.Generic.HashSet<Window>();

	/// <summary>
	/// True while the agreement is shown as a page of <paramref name="window"/>. The window's own keys (Escape =
	/// decline and exit, Enter = accept) must not act from behind the page.
	/// </summary>
	internal static bool IsOpenIn(Window window) => window != null && OpenIn.Contains(window);

	private SButton _done;

	private SClickable _closeX;

	internal ScrollViewer Scroll => _scroll;

	/// <summary>Set when the reader is hosted inside another window. Replaces closing the reader's own window.</summary>
	internal Action Dismissed;

	private void Dismiss()
	{
		if (Dismissed != null)
		{
			Dismissed();
		}
		else
		{
			Close();
		}
	}

	/// <summary>Takes the reader's visual tree out of its (never shown) window so it can live inside another window.</summary>
	internal UIElement DetachBody()
	{
		UIElement body = (UIElement)base.Content;
		base.Content = null;
		return body;
	}

	public EulaReaderWindow()
	{
		base.Title = "Ayn End User License Agreement";
		base.WindowStyle = WindowStyle.None;
		base.AllowsTransparency = true;
		base.Background = Brushes.Transparent;
		base.ResizeMode = ResizeMode.NoResize;
		base.ShowInTaskbar = false;
		base.UseLayoutRounding = true;
		base.SnapsToDevicePixels = true;
		base.Foreground = SettingsTheme.TextPrimary;
		base.FontFamily = SettingsTheme.Font;
		base.FontSize = 15.0;
		AynType.PrepareRoot(this, TypeSurface.Settings);
		AutomationProperties.SetName(this, base.Title);
		Border shell = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			Background = ThemeTokens.Bg,
			BorderBrush = ThemeTokens.BorderStrong,
			BorderThickness = new Thickness(1.0)
		};
		Grid grid = new Grid
		{
			RowDefinitions = 
			{
				new RowDefinition
				{
					Height = GridLength.Auto
				},
				new RowDefinition
				{
					Height = new GridLength(1.0, GridUnitType.Star)
				},
				new RowDefinition
				{
					Height = new GridLength(68.0)
				}
			}
		};
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(32.0, 28.0, 64.0, 16.0)
		};
		TrackedText element = new TrackedText("End User License Agreement", 22.0, -0.015)
		{
			HorizontalAlignment = HorizontalAlignment.Left
		};
		AutomationProperties.SetName(element, "Ayn End User License Agreement");
		stackPanel.Children.Add(element);
		grid.Children.Add(stackPanel);
		StackPanel stackPanel2 = new StackPanel
		{
			Margin = new Thickness(32.0, 4.0, 40.0, 24.0),
			MaxWidth = 600.0,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		bool first = true;
		EulaBlock[] blocks = EulaDocument.Blocks;
		foreach (EulaBlock eulaBlock in blocks)
		{
			if (eulaBlock.Kind != 0)
			{
				stackPanel2.Children.Add(Block(eulaBlock, first));
				first = false;
			}
		}
		_scroll = new ScrollViewer
		{
			Content = stackPanel2,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Focusable = true,
			FocusVisualStyle = SettingsTheme.FocusStyle(6.0)
		};
		KeyboardNavigation.SetIsTabStop(_scroll, isTabStop: true);
		AutomationProperties.SetName(_scroll, "Agreement text");
		Border element2 = new Border
		{
			BorderBrush = ThemeTokens.Rule,
			BorderThickness = new Thickness(0.0, 1.0, 0.0, 1.0),
			Child = _scroll
		};
		Grid.SetRow(element2, 1);
		grid.Children.Add(element2);
		Grid grid2 = new Grid
		{
			Margin = new Thickness(28.0, 0.0, 28.0, 0.0)
		};
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		SButton sButton = new SButton("Close")
		{
			Height = 36.0,
			Padding = new Thickness(20.0, 0.0, 20.0, 0.0),
			MinWidth = 96.0
		};
		((FrameworkElement)sButton.Child).HorizontalAlignment = HorizontalAlignment.Center;
		// Dismiss, not Close: when the reader is a page of another window its own window is never shown, and
		// Close() did nothing there, so the button looked dead.
		sButton.Click += delegate
		{
			Dismiss();
		};
		_done = sButton;
		Grid.SetColumn(sButton, 1);
		grid2.Children.Add(sButton);
		Grid.SetRow(grid2, 2);
		grid.Children.Add(grid2);
		SClickable close = new SClickable(8.0, "Close")
		{
			Width = 32.0,
			Height = 32.0,
			Background = Brushes.Transparent,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 14.0, 14.0, 0.0),
			ToolTip = "Close"
		};
		FrameworkElement frameworkElement = Glyphs.Create("close", 12.0, SettingsTheme.TextSecondary);
		frameworkElement.HorizontalAlignment = HorizontalAlignment.Center;
		frameworkElement.VerticalAlignment = VerticalAlignment.Center;
		close.Child = frameworkElement;
		close.MouseEnter += delegate
		{
			close.Background = ThemeTokens.AccentSoft;
		};
		close.MouseLeave += delegate
		{
			close.Background = Brushes.Transparent;
		};
		close.Click += delegate
		{
			Dismiss();
		};
		Grid.SetRowSpan(close, 3);
		grid.Children.Add(close);
		_closeX = close;
		shell.Child = grid;
		_shell = shell;
		base.Content = shell;
		AgreementPanel.FitWindow(this, shell, 680.0, 640.0);
		shell.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			if (e.GetPosition(shell).Y < 64.0 && e.ButtonState == MouseButtonState.Pressed)
			{
				try
				{
					DragMove();
				}
				catch
				{
				}
			}
		};
		base.PreviewKeyDown += delegate(object s, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				Dismiss();
				e.Handled = true;
			}
		};
		base.Loaded += delegate
		{
			base.Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)delegate
			{
				_scroll.Focus();
			});
		};
	}

	private static FrameworkElement Block(EulaBlock b, bool first)
	{
		switch (b.Kind)
		{
		case EulaBlockKind.H2:
		{
			TextBlock textBlock2 = SettingsTheme.Text(b.Text, 15.5, SettingsTheme.TextPrimary, AynType.Semibold);
			textBlock2.Margin = new Thickness(0.0, (!first) ? 22 : 0, 0.0, 6.0);
			AutomationProperties.SetHeadingLevel(textBlock2, AutomationHeadingLevel.Level2);
			return textBlock2;
		}
		case EulaBlockKind.LI:
		{
			Grid grid = new Grid();
			grid.Margin = new Thickness(4.0, 0.0, 0.0, 6.0);
			Grid grid2 = grid;
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(16.0)
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(1.0, GridUnitType.Star)
			});
			Ellipse ellipse = new Ellipse();
			ellipse.Width = 5.0;
			ellipse.Height = 5.0;
			ellipse.Fill = SettingsTheme.TextSecondary;
			ellipse.VerticalAlignment = VerticalAlignment.Top;
			ellipse.HorizontalAlignment = HorizontalAlignment.Left;
			ellipse.Margin = new Thickness(2.0, 8.0, 0.0, 0.0);
			Ellipse element = ellipse;
			grid2.Children.Add(element);
			TextBlock textBlock3 = Para(b.Text);
			textBlock3.Margin = new Thickness(0.0);
			Grid.SetColumn(textBlock3, 1);
			grid2.Children.Add(textBlock3);
			return grid2;
		}
		default:
		{
			TextBlock textBlock = Para(b.Text);
			if (first)
			{
				textBlock.Foreground = SettingsTheme.TextSecondary;
				textBlock.FontSize = 13.0;
			}
			return textBlock;
		}
		}
	}

	private static TextBlock Para(string text)
	{
		TextBlock textBlock = SettingsTheme.Text(text, 14.0, SettingsTheme.TextPrimary, FontWeights.Normal);
		textBlock.TextWrapping = TextWrapping.Wrap;
		textBlock.VerticalAlignment = VerticalAlignment.Top;
		textBlock.LineHeight = 21.0;
		textBlock.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
		textBlock.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
		return textBlock;
	}

	/// <summary>
	/// Shows the agreement as a page of <paramref name="owner"/>'s own window: it fills the window with the window's
	/// own background and corners, with "Back" where the window's main button sits, so reading it feels like moving
	/// to the next page rather than opening a pop-up. Back, the window's close key (Escape) or Alt+Left return to
	/// the page it was opened from.
	/// </summary>
	public static EulaReaderWindow ShowInline(Window owner)
	{
		// Never fall back to a separate pop-up window: find the Ayn setup window the link lives in instead.
		Window hostWindow = owner ?? FindAgreementHost();
		if (hostWindow == null || !(hostWindow.Content is UIElement original))
		{
			TransactionLogger.Warn("Agreement reader: no Ayn window to show it in.");
			return null;
		}
		if (OpenIn.Contains(hostWindow))
		{
			return null; // already showing; a double click must not stack a second copy
		}
		Grid host = null;
		try
		{
			var reader = new EulaReaderWindow();
			UIElement body = reader.DetachBody();
			reader.UseAsPage(original as Border);
			host = new Grid();
			hostWindow.Content = null;
			original.Visibility = Visibility.Hidden;
			host.Children.Add(original);
			host.Children.Add(body);
			hostWindow.Content = host;

			KeyEventHandler keys = null;
			keys = delegate(object s, KeyEventArgs e)
			{
				if (e.Key == Key.Escape || (e.Key == Key.Left && (Keyboard.Modifiers & ModifierKeys.Alt) != 0)
					|| (e.Key == Key.System && e.SystemKey == Key.Left))
				{
					e.Handled = true;
					reader.Dismissed?.Invoke();
				}
			};
			hostWindow.PreviewKeyDown += keys;
			OpenIn.Add(hostWindow);
			reader.Dismissed = delegate
			{
				hostWindow.PreviewKeyDown -= keys;
				OpenIn.Remove(hostWindow);
				reader.Dismissed = null;
				host.Children.Clear();
				original.Visibility = Visibility.Visible;
				hostWindow.Content = original;
			};
			reader.Scroll.Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)delegate
			{
				reader.Scroll.Focus();
			});
			return reader;
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("Agreement reader could not open inline: " + ex.Message);
			// Put the agreement page back exactly as it was, so the window is never left blank.
			try
			{
				host?.Children.Clear();
				original.Visibility = Visibility.Visible;
				if (!ReferenceEquals(hostWindow.Content, original))
				{
					hostWindow.Content = original;
				}
				OpenIn.Remove(hostWindow);
			}
			catch
			{
			}
		}
		return null;
	}

	/// <summary>The visible Ayn setup or agreement window, preferring the active one.</summary>
	private static Window FindAgreementHost()
	{
		Application app = Application.Current;
		if (app == null)
		{
			return null;
		}
		Window best = null;
		foreach (Window w in app.Windows)
		{
			if (!(w is OnboardingWindow) && !(w is AgreementWindow) || !w.IsVisible)
			{
				continue;
			}
			if (w.IsActive)
			{
				return w;
			}
			best ??= w;
		}
		return best;
	}

	/// <summary>Restyles the reader to fill its host window like one of that window's pages.</summary>
	private void UseAsPage(Border ownerRoot)
	{
		_shell.LayoutTransform = null;
		_shell.Width = double.NaN;
		_shell.Height = double.NaN;
		_shell.HorizontalAlignment = HorizontalAlignment.Stretch;
		_shell.VerticalAlignment = VerticalAlignment.Stretch;
		if (ownerRoot != null)
		{
			// Same frame as the window itself, so nothing looks like a second layer.
			_shell.CornerRadius = ownerRoot.CornerRadius;
			_shell.Background = ownerRoot.Background ?? ThemeTokens.Bg;
			_shell.BorderBrush = ownerRoot.BorderBrush;
			_shell.BorderThickness = ownerRoot.BorderThickness;
		}
		_closeX.Visibility = Visibility.Collapsed;
		_done.Text = "Back";
		_done.ToolTip = "Back to the agreement";
		AutomationProperties.SetName(_done, "Back");
	}
}
