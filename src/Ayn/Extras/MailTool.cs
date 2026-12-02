using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.Extras;
using WindowsBuddy.Extras.AiModels;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Tools;

namespace WindowsBuddy.Tools.Personal;

/// <summary>
/// Mail dock tool: unread count on the notch icon, the sync time, the latest messages, and the notes and agenda
/// found in them. Read-only Gmail through the App Password in Settings. Nothing is stored except the last summary in memory.
/// </summary>
public sealed class MailTool : AynPersonalToolBase
{
    private StackPanel _list;
    private TextBlock _status;
    private TextBlock _agenda;
    private Button _extract;

    public override string Id => "mail";
    public override string DisplayName => "Mail";
    public override bool RequiresNetwork => true;
    public override double DesiredWidth => 560.0;
    public override double DesiredHeight => 340.0;

    public override bool HasCollapsedBadge => GmailImapService.Instance.Cached.Unread > 0;

    public override CollapsedBadgeData GetCollapsedBadge()
    {
        int unread = GmailImapService.Instance.Cached.Unread;
        return unread > 0 ? new CollapsedBadgeData(unread > 99 ? "99+" : unread.ToString(), null, true) : null;
    }

    public override UIElement CreateIcon(double size, Brush stroke) => FluentIcons.Create("mail", size, stroke, filled: false);

    protected override FrameworkElement BuildView()
    {
        var root = new StackPanel { Margin = new Thickness(18) };
        root.Children.Add(new TextBlock
        {
            Text = "Mail",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.Text,
        });
        _status = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeTokens.Text2,
            Margin = new Thickness(0, 4, 0, 10),
            TextWrapping = TextWrapping.Wrap,
        };
        root.Children.Add(_status);
        _list = new StackPanel();
        root.Children.Add(_list);

        root.Children.Add(new TextBlock
        {
            Text = "Notes & agenda",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.Text2,
            Margin = new Thickness(0, 10, 0, 4),
        });
        _agenda = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeTokens.Text,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 6),
        };
        root.Children.Add(_agenda);

        _extract = new Button
        {
            Content = "Extract Email Agenda",
            Padding = new Thickness(10, 4, 10, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = ThemeTokens.Selection,
            Foreground = ThemeTokens.Text,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand,
        };
        _extract.Click += async delegate { await ExtractAgendaAsync(); };
        root.Children.Add(_extract);
        return root;
    }

    protected override void RefreshView()
    {
        if (_list == null) return;
        if (!GmailImapService.Instance.IsConfigured)
        {
            _status.Text = "Gmail is not connected. Add your address and App Password in Settings → Mail.";
            _list.Children.Clear();
            _agenda.Text = "";
            _extract.IsEnabled = false;
            return;
        }
        _extract.IsEnabled = true;
        Render(GmailImapService.Instance.Cached);
        _ = LoadAsync();
    }

    private void Render(MailSnapshot snapshot)
    {
        if (_list == null) return;
        _list.Children.Clear();
        var synced = snapshot.FetchedAt == DateTimeOffset.MinValue
            ? "Not synced yet"
            : "Synced " + snapshot.FetchedAt.ToLocalTime().ToString("h:mm tt", CultureInfo.InvariantCulture);
        _status.Text = (snapshot.FromCache ? "Offline · cached · " : "")
            + (snapshot.Unread == 0 ? "No unread mail" : snapshot.Unread + " unread") + " · " + synced;

        foreach (var m in snapshot.Latest)
        {
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            row.Children.Add(new TextBlock
            {
                Text = (m.IsUnread ? "● " : "") + m.Subject,
                FontSize = 13,
                FontWeight = m.IsUnread ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = ThemeTokens.Text,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            row.Children.Add(new TextBlock
            {
                Text = m.From + (string.IsNullOrWhiteSpace(m.Snippet) ? "" : "  ·  " + m.Snippet),
                FontSize = 11,
                Foreground = ThemeTokens.Text2,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            _list.Children.Add(row);
        }

        var items = MailOverview.ExtractAgenda(snapshot.Latest);
        _agenda.Text = items.Count == 0 ? "No notes or agenda items in the latest mail." : "• " + string.Join("\n• ", items);
    }

    /// <summary>Runs the same agenda summary the voice assistant uses, and shows it in the panel.</summary>
    private async System.Threading.Tasks.Task ExtractAgendaAsync()
    {
        _extract.IsEnabled = false;
        _agenda.Text = "Reading your latest mail…";
        try
        {
            _agenda.Text = await AssistantTools.EmailAgendaAsync();
        }
        catch (Exception ex)
        {
            _agenda.Text = "Could not read mail: " + ex.Message;
        }
        finally
        {
            _extract.IsEnabled = GmailImapService.Instance.IsConfigured;
        }
    }

    private async System.Threading.Tasks.Task LoadAsync()
    {
        var snapshot = await GmailImapService.Instance.SyncAsync(true);
        Application.Current?.Dispatcher.BeginInvoke(new Action(() => Render(snapshot)));
    }
}
