using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.Services.Media;

namespace WindowsBuddy.BuddyCapsule.UI;

public sealed class MediaTransportControls : StackPanel
{
	public readonly Button Previous;

	public readonly Button PlayPause;

	public readonly Button Next;

	private readonly ContentControl _play;

	private readonly Brush _ink;

	/// <summary>The play/pause glyph colour: the ink, or the contrasting ink on the round play button.</summary>
	private readonly Brush _playInk;

	private bool? _playing;

	public MediaViewState State { get; private set; }

	/// <summary>
	/// Previous, play/pause and next. The play/pause glyph is filled, so pause (two bars) and play (a triangle) read
	/// apart at a glance; outlined 12 px glyphs looked alike. With <paramref name="playFill"/>, play/pause also sits on a
	/// round button of that colour with <paramref name="playInk"/> glyphs, so it stands out from previous and next.
	/// </summary>
	public MediaTransportControls(Brush ink, double size = 22.0, Brush playFill = null, Brush playInk = null)
	{
		_ink = ink;
		_playInk = (playFill != null) ? (playInk ?? ink) : ink;
		base.Orientation = Orientation.Horizontal;
		Canvas canvas = VectorIcons.CreateSkipNextIcon(11.0, ink, ink);
		canvas.LayoutTransform = new ScaleTransform(-1.0, 1.0);
		Action action = delegate
		{
			MediaService.Instance.SkipPrevious(State);
		};
		Previous = Make(canvas, "Previous", size, null, action);
		_play = new ContentControl
		{
			Width = 12.0,
			Height = 12.0,
			IsHitTestVisible = false
		};
		PlayPause = Make(_play, "Play or pause", size, playFill, delegate
		{
			MediaViewState state = State;
			if (state != null)
			{
				Update(new MediaViewState(state.Present, !state.Playing, state.Title, state.Artist, state.Source, state.Artwork, state.Timeline, state.CanPlayPause, state.CanNext, state.CanPrevious, state.CanSeek, state.Generation, state.SessionId));
				MediaService.Instance.TogglePlayPause(state);
			}
		});
		Next = Make(VectorIcons.CreateSkipNextIcon(11.0, ink, ink), "Next", size, null, delegate
		{
			MediaService.Instance.SkipNext(State);
		});
		base.Children.Add(Previous);
		base.Children.Add(PlayPause);
		base.Children.Add(Next);
		Update(null);
	}

	private static Button Make(UIElement icon, string name, double size, Brush fill, Action action)
	{
		Button button = new Button
		{
			Width = size,
			Height = size,
			Padding = new Thickness(0.0),
			BorderThickness = new Thickness(0.0),
			Cursor = Cursors.Hand,
			Content = icon,
			ToolTip = name
		};
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		frameworkElementFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(Border));
		// Bound, not set: a brush set in a template is frozen when the template seals, and the fill is a live theme
		// brush that changes colour with the theme.
		button.Background = fill ?? Brushes.Transparent;
		frameworkElementFactory2.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory2.SetValue(Border.CornerRadiusProperty, new CornerRadius(size / 2.0));
		frameworkElementFactory2.AppendChild(frameworkElementFactory);
		button.Template = new ControlTemplate(typeof(Button))
		{
			VisualTree = frameworkElementFactory2
		};
		ToolTipService.SetShowOnDisabled(button, value: true);
		AutomationProperties.SetName(button, name);
		button.IsEnabledChanged += delegate
		{
			button.Opacity = (button.IsEnabled ? 1.0 : 0.3);
		};
		button.Click += delegate(object s, RoutedEventArgs e)
		{
			e.Handled = true;
			action();
		};
		return button;
	}

	public void Update(MediaViewState state)
	{
		State = state;
		bool flag = state?.Present ?? false;
		Previous.IsEnabled = flag && state.CanPrevious;
		PlayPause.IsEnabled = flag && state.CanPlayPause;
		Next.IsEnabled = flag && state.CanNext;
		bool flag2 = flag && state.Playing;
		if (_playing != flag2)
		{
			_playing = flag2;
			_play.Content = FluentIcons.Create(flag2 ? "pause" : "play", 12.0, _playInk, filled: true);
		}
		Previous.ToolTip = (Previous.IsEnabled ? "Previous" : "Previous is unavailable for this session");
		Next.ToolTip = (Next.IsEnabled ? "Next" : "Next is unavailable for this session");
		PlayPause.ToolTip = ((!PlayPause.IsEnabled) ? "Play/pause is unavailable for this session" : (flag2 ? "Pause" : "Play"));
		// Screen readers hear what the button will do now, not a fixed "Play or pause".
		AutomationProperties.SetName(PlayPause, flag2 ? "Pause" : "Play");
	}
}
