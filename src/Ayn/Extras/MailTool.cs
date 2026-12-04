using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.Extras;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Tools;

namespace WindowsBuddy.Tools.Personal;

/// <summary>
/// Mail dock tool: unread count on the notch icon and in the header, the sync time, the agenda found in the latest
/// mail, and the newest unread messages. Read-only Gmail through the App Password in Settings. Nothing is stored
/// except the last summary in memory.
/// </summary>
public sealed class MailTool : AynPersonalToolBase
{
    private ContentControl _pillHost;
    private TextBlock _status;
    private StackPanel _body;
    private Button _extract;

    public override string Id => "mail";
    public override string DisplayName => "Mail";
    public override bool RequiresNetwork => true;
    public override double DesiredWidth => 560.0;
    public override double DesiredHeight => 400.0;

    public override bool HasCollapsedBadge => GmailImapService.Instance.Cached.Unread > 0;

    public override CollapsedBadgeData GetCollapsedBadge()
    {
        int unread = GmailImapService.Instance.Cached.Unread;
        return unread > 0 ? new CollapsedBadgeData(unread > 99 ? "99+" : unread.ToString(), null, true) : null;
    }

    public override UIElement CreateIcon(double size, Brush stroke) => FluentIcons.Create("mail", size, stroke, filled: false);

    protected override FrameworkElement BuildView()
    {
        // The notch panel is a fixed 352 px tall and the tool dock covers the bottom of it, so every control
        // lives in the header and the body scrolls between them.
        var root = new Grid { Margin = new Thickness(18, 14, 18, 8) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // Two rows: the status line on top, the status pill and the action button below it. A button in the same row as
        // the status text had its label cut off in a narrow panel, so the action gets a row of its own.
        var header = new Grid();
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _pillHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        _extract = new Button
        {
            Content = "Extract Email Agenda",
            Padding = new Thickness(12, 4, 12, 4),
            MinWidth = 150,
            Margin = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            // The same accent pair the app's primary buttons use, which the theme check keeps readable in every theme.
            Background = ThemeTokens.AccentStrong,
            Foreground = ThemeTokens.AccentFg,
            BorderThickness = new Thickness(0),
            FontSize = 11,
            Cursor = System.Windows.Input.Cursors.Hand,
        };
        _extract.Click += async delegate { await ExtractAgendaAsync(); };
        var actions = new DockPanel { LastChildFill = false, HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(_pillHost, Dock.Left);
        DockPanel.SetDock(_extract, Dock.Right);
        actions.Children.Add(_pillHost);
        actions.Children.Add(_extract);
        // The status line fills the top row: unread count and sync time.
        _status = new TextBlock
        {
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.Text,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 0, 6),
        };
        Grid.SetRow(_status, 0);
        header.Children.Add(_status);
        Grid.SetRow(actions, 1);
        header.Children.Add(actions);
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var body = new StackPanel();
        _body = new StackPanel();
        body.Children.Add(_body);
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = body,
            Margin = new Thickness(0, 6, 0, 0),
        };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);
        return root;
    }

    protected override void RefreshView()
    {
        if (_body == null) return;
        if (!GmailImapService.Instance.IsConfigured)
        {
            _status.Text = GmailStatusText.NotConnected;
            _body.Children.Clear();
            _pillHost.Content = null;
            _extract.IsEnabled = false;
            return;
        }
        _extract.IsEnabled = true;
        Render(GmailImapService.Instance.Cached);
        _ = LoadAsync();
    }

    private void Render(MailSnapshot snapshot)
    {
        if (_body == null) return;
        var digest = MailDigestBuilder.Build(snapshot);
        var now = DateTimeOffset.Now;

        _pillHost.Content = digest.Unread > 0
            ? MailCardsView.CountPill(digest.Unread > 999 ? "999+" : digest.Unread.ToString("N0", CultureInfo.InvariantCulture))
            : null;
        var synced = digest.SyncedAt == DateTimeOffset.MinValue
            ? "Not synced yet"
            : "Synced " + digest.SyncedAt.ToLocalTime().ToString("h:mm tt", CultureInfo.InvariantCulture);
        _status.Text = (digest.FromCache ? "Offline · cached · " : "")
            + (digest.Unread == 0 ? "No unread mail" : digest.Unread.ToString("N0", CultureInfo.InvariantCulture) + " unread")
            + " · " + synced;

        MailCardsView.FillSummary(_body, digest, now);
    }

    /// <summary>Syncs now and shows the agenda and the newest unread messages in the panel.</summary>
    private async Task ExtractAgendaAsync()
    {
        _extract.IsEnabled = false;
        _status.Text = "Reading your latest mail…";
        try
        {
            var snapshot = await GmailImapService.Instance.SyncAsync(force: true);
            Render(snapshot);
        }
        catch (Exception ex)
        {
            _status.Text = "Could not read mail: " + ex.Message;
        }
        finally
        {
            _extract.IsEnabled = GmailImapService.Instance.IsConfigured;
        }
    }

    private async Task LoadAsync()
    {
        var snapshot = await GmailImapService.Instance.SyncAsync(true);
        Application.Current?.Dispatcher.BeginInvoke(new Action(() => Render(snapshot)));
    }
}
