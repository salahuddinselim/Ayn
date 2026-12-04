using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Ayn.Agent;
using WindowsBuddy.Tools.Assistant;

namespace WindowsBuddy.UI.Settings;

/// <summary>
/// Settings → Learned About You. Lists what Ayn was asked to remember, and lets the user edit, delete or clear
/// those items, add one, or pause learning. Every change is an explicit click; nothing is learned silently here.
/// </summary>
internal static class UserMemorySettingsPage
{
    // Small pieces of UI state that survive the page being rebuilt with ctx.Reload().
    private static string _editingId;
    private static string _draft = "";
    private static string _addError;
    private static bool _confirmClear;

    public static StackPanel Build(PageContext ctx)
    {
        var store = WindowsBuddy.Tools.Assistant.UserMemoryService.Store;
        var items = store.List();
        var page = SettingsPageLayout.Create("memory");

        page.Children.Add(SUI.SectionLabel("Learning"));
        page.Children.Add(SUI.Group(SUI.ToggleRow(
            "Learn what you tell Ayn",
            "When on, Ayn keeps the facts you ask it to remember and uses them in its answers. Turn it off to pause. Saved items stay until you delete them.",
            store.LearningEnabled,
            v => store.SetLearningEnabled(v),
            null,
            "setting-memory-learning",
            () => store.LearningEnabled)));
        page.Children.Add(SUI.Note("In the Assistant, type \"remember that …\" to save something, or \"forget …\" to delete it. Items are stored only on this PC and are never sent to a server."));

        page.Children.Add(SUI.SectionLabel("Saved (" + items.Count + ")"));
        if (items.Count == 0)
        {
            page.Children.Add(SUI.Note("Nothing saved yet."));
        }
        foreach (var item in items)
        {
            page.Children.Add(item.Id == _editingId ? EditRow(item, store, ctx) : ItemRow(item, store, ctx));
        }

        page.Children.Add(AddRow(store, ctx));

        if (items.Count > 0)
        {
            page.Children.Add(ClearRow(items.Count, store, ctx));
        }
        return page;
    }

    private static Border ItemRow(UserMemoryItem item, UserMemoryStore store, PageContext ctx)
    {
        var dock = new DockPanel { LastChildFill = true };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0) };

        var edit = new SButton("Edit");
        edit.Click += (_, _) =>
        {
            _editingId = item.Id;
            ctx.Reload();
        };
        var delete = new SButton("Delete");
        delete.Click += (_, _) =>
        {
            store.Delete(item.Id);
            if (_editingId == item.Id) _editingId = null;
            ctx.Reload();
        };
        actions.Children.Add(edit);
        actions.Children.Add(delete);
        DockPanel.SetDock(actions, Dock.Right);
        dock.Children.Add(actions);

        dock.Children.Add(SettingsTheme.Text(item.Text, 13.0, SettingsTheme.TextPrimary, FontWeights.Normal));
        return SUI.Group(dock);
    }

    private static Border EditRow(UserMemoryItem item, UserMemoryStore store, PageContext ctx)
    {
        var box = new TextBox
        {
            Text = item.Text,
            TextWrapping = TextWrapping.Wrap,
            Foreground = SettingsTheme.TextPrimary,
            Background = SettingsTheme.GroupBg,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(4),
            MaxLength = UserMemoryStore.MaxTextLength,
        };
        var dock = new DockPanel { LastChildFill = true };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0) };

        var save = new SButton("Save", SButtonKind.Primary);
        save.Click += (_, _) =>
        {
            // Refuse blank or sensitive text quietly: the row stays in edit mode so the user can fix it.
            if (store.Update(item.Id, box.Text) is not null)
            {
                _editingId = null;
            }
            ctx.Reload();
        };
        var cancel = new SButton("Cancel");
        cancel.Click += (_, _) =>
        {
            _editingId = null;
            ctx.Reload();
        };
        actions.Children.Add(save);
        actions.Children.Add(cancel);
        DockPanel.SetDock(actions, Dock.Right);
        dock.Children.Add(actions);
        dock.Children.Add(box);
        return SUI.Group(dock);
    }

    private static UIElement AddRow(UserMemoryStore store, PageContext ctx)
    {
        var box = new TextBox
        {
            Text = _draft,
            Foreground = SettingsTheme.TextPrimary,
            Background = SettingsTheme.GroupBg,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(4),
            MaxLength = UserMemoryStore.MaxTextLength,
        };
        var dock = new DockPanel { LastChildFill = true };
        var add = new SButton("Add", SButtonKind.Primary);
        add.Click += (_, _) =>
        {
            var saved = store.Add(box.Text);
            if (saved is null)
            {
                _addError = store.LearningEnabled
                    ? "That was not saved. It is empty, too long, already saved, or looks like private data."
                    : "Learning is paused. Turn it on to add items.";
                _draft = box.Text;
            }
            else
            {
                _addError = null;
                _draft = "";
            }
            ctx.Reload();
        };
        DockPanel.SetDock(add, Dock.Right);
        dock.Children.Add(add);
        dock.Children.Add(box);

        var stack = new StackPanel();
        stack.Children.Add(SUI.SectionLabel("Add something"));
        stack.Children.Add(SUI.Group(dock));
        if (_addError is not null)
        {
            stack.Children.Add(SUI.Note(_addError));
        }
        return stack;
    }

    private static Border ClearRow(int count, UserMemoryStore store, PageContext ctx)
    {
        var dock = new DockPanel { LastChildFill = true };
        if (!_confirmClear)
        {
            var clear = new SButton("Clear all…");
            clear.Click += (_, _) =>
            {
                _confirmClear = true;
                ctx.Reload();
            };
            DockPanel.SetDock(clear, Dock.Right);
            dock.Children.Add(clear);
            dock.Children.Add(SettingsTheme.Text("Remove every saved item (" + count + ").", 13.0, SettingsTheme.TextSecondary, FontWeights.Normal));
            return SUI.Group(dock);
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var yes = new SButton("Yes, clear all", SButtonKind.Primary);
        yes.Click += (_, _) =>
        {
            store.Clear();
            _confirmClear = false;
            _editingId = null;
            ctx.Reload();
        };
        var no = new SButton("Cancel");
        no.Click += (_, _) =>
        {
            _confirmClear = false;
            ctx.Reload();
        };
        actions.Children.Add(yes);
        actions.Children.Add(no);
        DockPanel.SetDock(actions, Dock.Right);
        dock.Children.Add(actions);
        dock.Children.Add(SettingsTheme.Text("Clear all " + count + " saved items? This cannot be undone.", 13.0, SettingsTheme.TextPrimary, FontWeights.Normal));
        return SUI.Group(dock);
    }
}
