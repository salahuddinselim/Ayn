using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.Extras;

/// <summary>
/// The card layout for mail: message cards, agenda rows and section headers. Shared by the notch Mail panel and
/// the Settings summary, so both look the same. Colours come from the theme tokens, which keep them readable in
/// every theme.
/// </summary>
public static class MailCardsView
{
    private const double CardRadius = 10;

    /// <summary>One message: avatar, sender, category tag, time, subject and a one-line gist.</summary>
    public static UIElement MessageCard(DigestMessage d, DateTimeOffset now)
    {
        var m = d.Mail;
        var unread = m.IsUnread;
        var avatar = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(15),
            Background = unread ? ThemeTokens.AccentSoft : ThemeTokens.Surface3,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = MailDigestBuilder.Initials(d.Name),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = unread ? ThemeTokens.Accent : ThemeTokens.Text2,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };

        var sender = new TextBlock
        {
            Text = d.Name,
            FontSize = 12,
            FontWeight = unread ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = ThemeTokens.Text2,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var date = new TextBlock
        {
            Text = MailDigestBuilder.RelativeDate(m.Date, now),
            FontSize = 11,
            Foreground = ThemeTokens.Text3,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var top = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(date, Dock.Right);
        top.Children.Add(date);
        top.Children.Add(CategoryTag(d.Category));
        top.Children.Add(sender);

        var subject = new TextBlock
        {
            Text = MailDigestBuilder.CleanSubject(m.Subject),
            FontSize = 13,
            FontWeight = unread ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = ThemeTokens.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 0),
        };

        var body = new StackPanel();
        body.Children.Add(top);
        body.Children.Add(subject);
        if (!string.IsNullOrWhiteSpace(d.Gist) && d.Gist != subject.Text)
        {
            body.Children.Add(new TextBlock
            {
                Text = d.Gist,
                FontSize = 11.5,
                Foreground = ThemeTokens.Text2,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 30,
                Margin = new Thickness(0, 3, 0, 0),
            });
        }

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(avatar, 0);
        Grid.SetColumn(body, 1);
        body.Margin = new Thickness(10, 0, 0, 0);
        row.Children.Add(avatar);
        row.Children.Add(body);

        return Card(row);
    }

    public static UIElement AgendaRow(AgendaItem item, DateTimeOffset now)
    {
        var (label, background, foreground) = KindStyle(item.Kind);
        var tag = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = background,
            Padding = new Thickness(7, 2, 7, 2),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Text = label, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = foreground },
        };
        var title = new TextBlock
        {
            Text = item.Title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.Text,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxHeight = 38,
        };
        var meta = new TextBlock
        {
            Text = item.From + "  ·  " + MailDigestBuilder.RelativeDate(item.Date, now),
            FontSize = 11,
            Foreground = ThemeTokens.Text2,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 3, 0, 0),
        };
        var text = new StackPanel();
        text.Children.Add(title);
        text.Children.Add(meta);

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(tag, 0);
        Grid.SetColumn(text, 1);
        text.Margin = new Thickness(10, 0, 0, 0);
        row.Children.Add(tag);
        row.Children.Add(text);

        return Card(row);
    }

    /// <summary>A quiet line for "nothing here", so an empty section never looks broken.</summary>
    public static UIElement Empty(string message) => Card(new TextBlock
    {
        Text = message,
        FontSize = 12,
        Foreground = ThemeTokens.Text2,
        TextWrapping = TextWrapping.Wrap,
    });

    public static UIElement SectionHeader(string title, string trailing = null)
    {
        var header = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 12, 0, 6) };
        if (!string.IsNullOrEmpty(trailing))
        {
            var count = new TextBlock
            {
                Text = trailing,
                FontSize = 11,
                Foreground = ThemeTokens.Text3,
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(count, Dock.Right);
            header.Children.Add(count);
        }
        header.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.Text2,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return header;
    }

    /// <summary>The unread count, shown as a small accent pill.</summary>
    public static UIElement CountPill(string text) => new Border
    {
        Background = ThemeTokens.AccentStrong,
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(9, 3, 9, 3),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.AccentFg,
        },
    };

    /// <summary>
    /// Fills a panel with the summary: one line of category counts, the items that need action, then the latest
    /// messages grouped by what they are. Used by the notch panel and the Settings summary, so both show the same rows.
    /// </summary>
    public static void FillSummary(Panel target, MailDigest digest, DateTimeOffset now)
    {
        target.Children.Clear();
        var counts = MailDigestBuilder.CountLine(digest.Counts);
        target.Children.Add(new TextBlock
        {
            Text = counts.Length == 0 ? "Nothing new in the latest mail." : counts,
            FontSize = 12,
            Foreground = ThemeTokens.Text,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 2),
        });

        if (digest.Agenda.Count > 0)
        {
            target.Children.Add(SectionHeader("To do", digest.Agenda.Count + (digest.Agenda.Count == 1 ? " item" : " items")));
            foreach (var item in digest.Agenda) target.Children.Add(AgendaRow(item, now));
        }

        target.Children.Add(SectionHeader("Latest mail", digest.Unread.ToString("N0", CultureInfo.InvariantCulture) + " unread in total"));
        if (digest.Messages.Count == 0)
            target.Children.Add(Empty("No messages yet. Sync to load your latest mail."));
        foreach (var m in digest.Messages) target.Children.Add(MessageCard(m, now));
    }

    /// <summary>A small coloured tag with the message category, placed after the sender name.</summary>
    private static UIElement CategoryTag(MailCategory category)
    {
        var (background, foreground) = CategoryStyle(category);
        return new Border
        {
            Background = background,
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = MailDigestBuilder.Label(category),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = foreground,
            },
        };
    }

    private static (Brush Background, Brush Foreground) CategoryStyle(MailCategory category) => category switch
    {
        MailCategory.NeedsAction => (ThemeTokens.WarningSoft, ThemeTokens.Warning),
        MailCategory.Security => (ThemeTokens.DangerSoft, ThemeTokens.Danger),
        MailCategory.Receipt => (ThemeTokens.InfoSoft, ThemeTokens.Info),
        MailCategory.Update => (ThemeTokens.Surface3, ThemeTokens.Text2),
        _ => (ThemeTokens.Surface3, ThemeTokens.Text3),
    };

    private static (string Label, Brush Background, Brush Foreground) KindStyle(AgendaKind kind) => kind switch
    {
        AgendaKind.Deadline => ("Deadline", ThemeTokens.DangerSoft, ThemeTokens.Danger),
        AgendaKind.Meeting => ("Meeting", ThemeTokens.InfoSoft, ThemeTokens.Info),
        AgendaKind.Reply => ("Reply", ThemeTokens.WarningSoft, ThemeTokens.Warning),
        _ => ("Reminder", ThemeTokens.Surface3, ThemeTokens.Text2),
    };

    private static Border Card(UIElement child) => new Border
    {
        Background = ThemeTokens.Surface2,
        CornerRadius = new CornerRadius(CardRadius),
        Padding = new Thickness(12, 9, 12, 9),
        Margin = new Thickness(0, 0, 0, 6),
        Child = child,
    };
}
