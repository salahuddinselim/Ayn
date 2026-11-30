using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.Extras;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Tools;

namespace WindowsBuddy.Tools.Personal;

/// <summary>
/// Mail dock tool: unread count on the notch icon, and the latest messages (sender and subject) when opened.
/// Read-only Gmail through the Google sign-in in Settings. Nothing is stored except the last summary in memory.
/// </summary>
public sealed class MailTool : AynPersonalToolBase
{
    private StackPanel _list;
    private TextBlock _status;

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
            Margin = new Thickness(0, 4, 0, 12),
            TextWrapping = TextWrapping.Wrap,
        };
        root.Children.Add(_status);
        _list = new StackPanel();
        root.Children.Add(_list);
        return root;
    }

    protected override void RefreshView()
    {
        if (_list == null) return;
        if (!GmailImapService.Instance.IsConfigured)
        {
            _status.Text = "Gmail is not connected. Add your address and App Password in Settings → Mail.";
            _list.Children.Clear();
            return;
        }
        Render(GmailImapService.Instance.Cached);
        _ = LoadAsync();
    }

    private void Render(MailSnapshot snapshot)
    {
        if (_list == null) return;
        _list.Children.Clear();
        _status.Text = (snapshot.FromCache ? "Offline · cached · " : "") +
            (snapshot.Unread == 0 ? "No unread mail." : snapshot.Unread + " unread");
        foreach (var m in snapshot.Latest)
        {
            _list.Children.Add(new TextBlock
            {
                Text = (m.IsUnread ? "● " : "") + m.Subject + "  ·  " + m.From,
                FontSize = 13,
                Foreground = ThemeTokens.Text,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 0, 8),
            });
        }
    }

    private async System.Threading.Tasks.Task LoadAsync()
    {
        var snapshot = await GmailImapService.Instance.SyncAsync(true);
        Application.Current?.Dispatcher.BeginInvoke(new Action(() => Render(snapshot)));
    }
}
