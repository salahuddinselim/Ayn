using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Extras;
using WindowsBuddy.Tools;
using WindowsBuddy.Tools.Timer;

namespace WindowsBuddy.Tools.Personal;

public abstract class AynPersonalToolBase : IBuddyTool
{
    private FrameworkElement _view;

    public abstract string Id { get; }

    public abstract string DisplayName { get; }

    public virtual ToolCategory Category => ToolCategory.Utility;

    public bool IsEnabled { get; set; } = true;

    public int OrderIndex { get; set; } = 30;

    public virtual bool HasCollapsedBadge => false;

    public bool IsInitialized { get; private set; }

    public virtual bool RequiresNetwork => false;

    public ToolState State { get; private set; } = ToolState.Idle;

    public virtual double DesiredWidth => 620.0;

    public virtual double DesiredHeight => 330.0;

    public virtual CollapsedBadgeData GetCollapsedBadge() => null;

    public abstract UIElement CreateIcon(double size, Brush stroke);

    protected abstract FrameworkElement BuildView();

    protected virtual void RefreshView() { }

    public UIElement CreateView() => _view ??= BuildView();

    public UIElement GetHeaderActions() => null;

    public void Initialize()
    {
        if (IsInitialized) return;
        IsInitialized = true;
        RefreshView();
    }

    public void Shutdown() => IsInitialized = false;

    public void OnActivated()
    {
        State = ToolState.Active;
        if (!IsInitialized) Initialize();
        RefreshView();
    }

    public void OnDeactivated() => State = ToolState.Idle;
}

public sealed class BreaksTool : AynPersonalToolBase
{
    private TextBlock _status;
    private readonly AynExtrasService _svc = AynExtrasService.Instance;
    private StackPanel _controls;
    private TextBlock _countdown;
    private TextBox _minutesBox;
    private int _minutes = BreakScheduler.DefaultBreakMinutes;
    private string _renderedState = "";
    private System.Windows.Threading.DispatcherTimer _clock;

    public BreaksTool() => OrderIndex = 2;

    public override string Id => "breaks";
    public override string DisplayName => "Breaks & Meals";

    // Breaks & meals pause work — a pause/rest cue, not a generic notification bell.
    public override UIElement CreateIcon(double size, Brush stroke) => FluentIcons.Create("pause", size, stroke, filled: false);

    protected override FrameworkElement BuildView()
    {
        var root = new StackPanel { Margin = new Thickness(18, 14, 18, 14) };
        root.Children.Add(Heading("Breaks & Meals"));
        _status = new TextBlock
        {
            Foreground = ThemeTokens.Text,
            FontSize = 15,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 14, 0, 0)
        };
        root.Children.Add(_status);
        _controls = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
        root.Children.Add(_controls);
        _clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clock.Tick += delegate { UpdateCountdown(); };
        _clock.Start();
        Render();
        return root;
    }

    protected override void RefreshView()
    {
        if (_status == null) return;
        Render();
    }

    /// <summary>The state name used to decide which action buttons to show.</summary>
    private string BreakState() => !_svc.Breaks.OnBreak ? "idle" : _svc.Breaks.Paused ? "paused" : "running";

    /// <summary>
    /// True when the action buttons must be rebuilt for a state change. Pure, so the decision is unit-tested.
    /// </summary>
    public static bool NeedsRebuild(string renderedState, string currentState) => renderedState != currentState;

    /// <summary>The countdown text: the live readout during a break, otherwise the selected length.</summary>
    public static string CountdownText(BreakScheduler breaks, int selectedMinutes) =>
        breaks.OnBreak ? breaks.Countdown : BreakScheduler.Format(TimeSpan.FromMinutes(BreakScheduler.Clamp(selectedMinutes)));

    private bool _rendering;

    /// <summary>Rebuilds the status line, presets, minutes box, countdown and action buttons.</summary>
    private void Render()
    {
        if (_controls == null || _rendering) return;
        _rendering = true;
        try
        {
            RenderCore();
        }
        finally
        {
            _rendering = false;
        }
    }

    private void RenderCore()
    {
        // Record the state first. The countdown update below compares against it, so it must not ask for a rebuild.
        _renderedState = BreakState();
        var cfg = _svc.Config;
        var work = Math.Max(0, cfg.WorkMinutes - _svc.ActiveWork.TotalMinutes);
        _status.Text = _svc.OnBreak
            ? (_svc.Breaks.Paused ? "Break paused." : "On break.")
            : $"Break in {work:0} min. Lunch at {cfg.LunchTime}, dinner at {cfg.DinnerTime}.";

        _controls.Children.Clear();
        var presets = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var minutes in new[] { 2, 5, 10, 15 })
        {
            int chosen = minutes;
            presets.Children.Add(ActionButton(minutes + "m", () => { _minutes = chosen; _minutesBox.Text = chosen.ToString(); Render(); },
                active: chosen == _minutes));
        }
        _controls.Children.Add(presets);

        var minutesRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        minutesRow.Children.Add(new TextBlock { Text = "Minutes", Foreground = ThemeTokens.Text2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        _minutesBox = new TextBox
        {
            Width = 60,
            Text = _minutes.ToString(),
            Background = ThemeTokens.Selection,
            Foreground = ThemeTokens.Text,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 2, 6, 2),
        };
        _minutesBox.KeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter) { CommitMinutes(); e.Handled = true; }
        };
        _minutesBox.LostFocus += delegate { CommitMinutes(); };
        minutesRow.Children.Add(_minutesBox);
        _controls.Children.Add(minutesRow);

        _countdown = new TextBlock
        {
            FontSize = 32,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.Text,
            Margin = new Thickness(0, 12, 0, 8),
        };
        _countdown.Text = CountdownText(_svc.Breaks, _minutes);
        _controls.Children.Add(_countdown);

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        if (!_svc.Breaks.OnBreak)
        {
            actions.Children.Add(ActionButton("Start Break", () => { _svc.StartBreak(_minutes); Render(); }));
            actions.Children.Add(ActionButton("Skip Break", () => { _svc.SkipBreak(); Render(); }));
        }
        else
        {
            if (_svc.Breaks.Paused) actions.Children.Add(ActionButton("Resume", () => { _svc.Breaks.Resume(); Render(); }));
            else actions.Children.Add(ActionButton("Pause", () => { _svc.Breaks.Pause(); Render(); }));
            actions.Children.Add(ActionButton("Skip Break", () => { _svc.SkipBreak(); Render(); }));
            actions.Children.Add(ActionButton("End Break", () => { _svc.Breaks.End(); Render(); }));
        }
        _controls.Children.Add(actions);
    }

    /// <summary>Updates only the readout each second, and rebuilds the buttons when the break state changes.</summary>
    private void UpdateCountdown()
    {
        if (_controls == null || _countdown == null || _rendering) return;
        if (NeedsRebuild(_renderedState, BreakState()))
        {
            Render();
            return;
        }
        _countdown.Text = CountdownText(_svc.Breaks, _minutes);
    }

    /// <summary>Reads the minutes box, clamps it to 1..120, and redraws. Invalid text restores the last value.</summary>
    private void CommitMinutes()
    {
        if (_minutesBox == null) return;
        if (int.TryParse(_minutesBox.Text.Trim(), out var typed)) _minutes = BreakScheduler.Clamp(typed);
        if (_minutesBox.Text != _minutes.ToString())
        {
            _minutesBox.Text = _minutes.ToString();
        }
        UpdateCountdown();
    }

    internal static TextBlock Heading(string text) => new TextBlock
    {
        Text = text,
        Foreground = ThemeTokens.Text,
        FontSize = 20,
        FontWeight = FontWeights.SemiBold
    };

    /// <summary>A button template with 8 px rounded corners that follows the button's own colors and padding.</summary>
    internal static System.Windows.Controls.ControlTemplate RoundedButtonTemplate()
    {
        var border = new System.Windows.FrameworkElementFactory(typeof(System.Windows.Controls.Border));
        border.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new System.Windows.CornerRadius(8));
        foreach (var property in new[] { System.Windows.Controls.Border.BackgroundProperty, System.Windows.Controls.Border.BorderBrushProperty, System.Windows.Controls.Border.BorderThicknessProperty, System.Windows.Controls.Border.PaddingProperty })
        {
            var binding = new System.Windows.Data.Binding(property.Name)
            {
                RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent
            };
            border.SetBinding(property, binding);
        }
        var content = new System.Windows.FrameworkElementFactory(typeof(System.Windows.Controls.ContentPresenter));
        content.SetValue(System.Windows.FrameworkElement.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        content.SetValue(System.Windows.FrameworkElement.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        content.SetBinding(System.Windows.Controls.ContentPresenter.ContentProperty, new System.Windows.Data.Binding("Content")
        {
            RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent
        });
        border.AppendChild(content);
        return new System.Windows.Controls.ControlTemplate(typeof(Button)) { VisualTree = border };
    }

    internal static Button ActionButton(string label, Action action, bool active = false)
    {
        var button = new Button
        {
            Content = label,
            Height = 32,
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 0, 10, 0),
            BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        // The active button is filled with the text colour, so its label uses the inverse colour: black on a dark
        // theme's white fill, white on the White theme's dark fill. A fixed black label vanished on light themes.
        button.Style = SurfaceStyle(
            active ? ThemeTokens.Text : ThemeTokens.Surface2,
            active ? ThemeTokens.Inverse : ThemeTokens.Text,
            ThemeTokens.Border);
        button.Template = RoundedButtonTemplate();
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>A button style with an explicit disabled state, so IsEnabled=false never shows a white fill.</summary>
    /// <remarks>
    /// The colours are bound (<see cref="ThemeTokens.Ref"/>), never set directly: WPF freezes a brush placed in a
    /// style when the style seals, and these are the shared theme brushes. Setting them froze Text, Surface2, Border
    /// and Selection for the whole app the first time Breaks or Salat opened, so later theme changes left white text
    /// on the light theme. The disabled look also follows the theme instead of fixed dark greys.
    /// </remarks>
    internal static Style SurfaceStyle(System.Windows.Media.Brush background, System.Windows.Media.Brush foreground, System.Windows.Media.Brush border)
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, ThemeTokens.Ref(background)));
        style.Setters.Add(new Setter(Control.ForegroundProperty, ThemeTokens.Ref(foreground)));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, ThemeTokens.Ref(border)));
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(Control.BackgroundProperty, ThemeTokens.Ref(ThemeTokens.Surface3)));
        disabled.Setters.Add(new Setter(Control.ForegroundProperty, ThemeTokens.Ref(ThemeTokens.TextDisabled)));
        disabled.Setters.Add(new Setter(Control.BorderBrushProperty, ThemeTokens.Ref(ThemeTokens.Border)));
        style.Triggers.Add(disabled);
        return style;
    }
}

/// <summary>
/// Salat tracker: the five prayers for a selected day, each Pending, Completed or Missed. The date selector
/// reaches back <see cref="MaxDaysBack"/> days so prayers missed while away can be marked later. The summary
/// shows the all-five streak, total completed days, the selected day's progress, and recent misses.
/// </summary>
public sealed class SalatTool : AynPersonalToolBase
{
    public const int MaxDaysBack = 60;

    /// <summary>Tall enough for the five prayer rows, the date row, and all four summary lines above the dock.</summary>
    public override double DesiredHeight => 470.0;

    private DateTime _selected;
    private TextBlock _date;
    private Button _prev;
    private Button _next;
    private StackPanel _rows;
    private TextBlock _summary;

    public SalatTool() => OrderIndex = 3;

    public override string Id => "salat";
    public override string DisplayName => "Salat Times";

    // Salat times follow the lunar/prayer calendar — crescent moon, not a generic clock.
    public override UIElement CreateIcon(double size, Brush stroke) => FluentIcons.Create("weather_moon", size, stroke, filled: false);

    protected override FrameworkElement BuildView()
    {
        _selected = WindowsBuddy.Tools.Timer.SalatLogService.Instance.Today;
        var root = new StackPanel { Margin = new Thickness(18, 14, 18, 14) };
        root.Children.Add(BreaksTool.Heading("Salat times"));

        var dateRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 10) };
        _prev = NavButton("‹ Previous day", delegate { Move(-1); });
        _date = new TextBlock
        {
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.Text,
            Margin = new Thickness(12, 4, 12, 0),
            MinWidth = 150,
        };
        _next = NavButton("Next day ›", delegate { Move(1); });
        dateRow.Children.Add(_prev);
        dateRow.Children.Add(_date);
        dateRow.Children.Add(_next);
        root.Children.Add(dateRow);

        _rows = new StackPanel();
        root.Children.Add(_rows);

        _summary = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeTokens.Text2,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0),
        };
        root.Children.Add(_summary);
        return root;
    }

    protected override void RefreshView()
    {
        if (_rows == null) return;
        Render();
    }

    private void Move(int days)
    {
        var today = WindowsBuddy.Tools.Timer.SalatLogService.Instance.Today;
        var candidate = _selected.AddDays(days);
        if (candidate > today || candidate < today.AddDays(-MaxDaysBack)) return;
        _selected = candidate;
        Render();
    }

    private void Render()
    {
        var log = WindowsBuddy.Tools.Timer.SalatLogService.Instance;
        var today = log.Today;
        _date.Text = _selected.Date == today ? "Today · " + _selected.ToString("ddd, MMM d") : _selected.ToString("ddd, MMM d");
        _prev.IsEnabled = _selected.Date > today.AddDays(-MaxDaysBack);
        _next.IsEnabled = _selected.Date < today;

        var times = AynExtrasService.Instance.PrayersOn(_selected).ToDictionary(p => p.Name, p => p.Time, StringComparer.OrdinalIgnoreCase);
        _rows.Children.Clear();
        foreach (var name in WindowsBuddy.Tools.Timer.SalatLogService.Prayers)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new TextBlock { Text = AynSalatService.DisplayName(name, _selected), FontSize = 13, Foreground = ThemeTokens.Text, VerticalAlignment = VerticalAlignment.Center };
            var time = new TextBlock
            {
                Text = times.TryGetValue(name, out var t) ? t.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture) : "—",
                FontSize = 12,
                Foreground = ThemeTokens.Text2,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(time, 1);

            var states = new StackPanel { Orientation = Orientation.Horizontal };
            var current = log.GetStatus(_selected, name);
            states.Children.Add(StateButton("Pending", name, PrayerStatus.Pending, current));
            states.Children.Add(StateButton("Completed ✓", name, PrayerStatus.Completed, current));
            states.Children.Add(StateButton("Missed ✕", name, PrayerStatus.Missed, current));
            Grid.SetColumn(states, 2);

            row.Children.Add(label);
            row.Children.Add(time);
            row.Children.Add(states);
            _rows.Children.Add(row);
        }

        _summary.Text = SummaryText(log, _selected);
    }

    /// <summary>The streak, totals, progress and recent misses, as plain lines. Pure over the log, so it is unit-tested.</summary>
    public static string SummaryText(WindowsBuddy.Tools.Timer.SalatLogService log, DateTime selected)
    {
        var missed = log.MissedLines(30);
        var lines = new System.Collections.Generic.List<string>
        {
            "Current all-5 streak: " + log.CurrentStreak() + (log.CurrentStreak() == 1 ? " day" : " days"),
            "Total completed days: " + log.TotalCompletedDays(),
            "Selected day: " + log.CompletedCount(selected) + " / 5 completed" + (selected.Date == log.Today ? " today" : ""),
            missed.Count == 0 ? "No missed prayers in the last 30 days." : "Recent missed prayers:",
        };
        foreach (var m in missed.Take(8)) lines.Add("  " + m);
        return string.Join("\n", lines);
    }

    private void SetStatus(string prayer, PrayerStatus status)
    {
        WindowsBuddy.Tools.Timer.SalatLogService.Instance.SetStatus(_selected, prayer, status);
        Render();
    }

    private Button StateButton(string text, string prayer, PrayerStatus state, PrayerStatus current)
    {
        bool active = state == current;
        var button = new Button
        {
            Content = text,
            Margin = new Thickness(0, 0, 6, 0),
            Padding = new Thickness(8, 3, 8, 3),
            FontSize = 11,
            Background = active ? ThemeTokens.Text : ThemeTokens.Selection,
            // Inverse on the text-coloured fill, so the active label reads on light and dark themes alike.
            Foreground = active ? ThemeTokens.Inverse : ThemeTokens.Text,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand,
        };
        button.Click += delegate { SetStatus(prayer, state); };
        return button;
    }

    private static Button NavButton(string text, Action onClick)
    {
        var button = new Button
        {
            Content = text,
            Padding = new Thickness(8, 3, 8, 3),
            FontSize = 12,
            BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand,
        };
        button.Style = BreaksTool.SurfaceStyle(ThemeTokens.Selection, ThemeTokens.Text, ThemeTokens.Border);
        // Without its own template, a disabled button takes the Windows default look: a white box on a dark theme.
        button.Template = BreaksTool.RoundedButtonTemplate();
        button.Click += delegate { onClick(); };
        return button;
    }
}
