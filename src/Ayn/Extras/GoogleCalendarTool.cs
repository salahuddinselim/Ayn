using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Tools;
using WindowsBuddy.Tools.Personal;

namespace WindowsBuddy.Extras;

/// <summary>
/// Dock tool for the zero-OAuth Google Calendar. Renders the cached iCal events immediately
/// and refreshes in the background; a failure keeps the cached list on screen.
/// </summary>
public sealed class GoogleCalendarTool : AynPersonalToolBase
{
    private StackPanel _list;
    private TextBlock _status;

    public GoogleCalendarTool() => OrderIndex = 14;

    public override string Id => "gcal";
    public override string DisplayName => "Google Calendar";
    public override bool RequiresNetwork => true;
    public override double DesiredWidth => 580.0;
    public override double DesiredHeight => 340.0;

    public override UIElement CreateIcon(double size, Brush stroke) =>
        FluentIcons.Create("calendar_ltr", size, stroke, filled: false);

    protected override FrameworkElement BuildView()
    {
        var root = new StackPanel { Margin = new Thickness(18, 14, 18, 14) };
        root.Children.Add(new TextBlock
        {
            Text = "Google Calendar",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.Text
        });
        _status = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeTokens.Text2,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 12)
        };
        root.Children.Add(_status);
        _list = new StackPanel();
        root.Children.Add(_list);
        return root;
    }

    protected override void RefreshView()
    {
        if (_list == null) return;
        var service = GoogleIcsCalendarService.Instance;
        if (!service.IsConfigured)
        {
            _status.Text = "Add your secret iCal address in Settings → Google Calendar. No sign-in needed.";
            _list.Children.Clear();
            return;
        }
        Render(service.Today(DateTime.Now), "Today", service.Cached.FromCache);
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        var service = GoogleIcsCalendarService.Instance;
        await service.SyncAsync(true);
        Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_list == null) return;
            var snapshot = service.Cached;
            Render(service.Today(DateTime.Now), snapshot.FromCache ? "Today · cached" : "Today", snapshot.FromCache);
        }));
    }

    private void Render(IReadOnlyList<CalendarOccurrence> events, string heading, bool cached)
    {
        if (_list == null) return;
        _list.Children.Clear();
        _status.Text = cached ? "Offline · showing saved events." : heading + " · " + events.Count + " events";
        if (events.Count == 0)
        {
            _list.Children.Add(new TextBlock
            {
                Text = "Nothing scheduled today.",
                FontSize = 13,
                Foreground = ThemeTokens.Text2
            });
            return;
        }
        foreach (var e in events.Take(12))
        {
            var when = e.AllDay ? "All day" : e.Start.ToString("h:mm tt") +
                (e.End.HasValue ? " – " + e.End.Value.ToString("h:mm tt") : "");
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            row.Children.Add(new TextBlock
            {
                Text = e.Title,
                FontSize = 14,
                Foreground = ThemeTokens.Text,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            row.Children.Add(new TextBlock
            {
                Text = when + (string.IsNullOrWhiteSpace(e.Location) ? "" : " · " + e.Location),
                FontSize = 12,
                Foreground = ThemeTokens.Text2
            });
            _list.Children.Add(row);
        }
    }
}
