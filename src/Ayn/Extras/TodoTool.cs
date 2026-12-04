using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Services;

namespace WindowsBuddy.Tools.Personal;

public sealed class TodoItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DoneAt { get; set; }
}

public static class TodoStore
{
    /// <summary>Completed tasks stay visible for this long after they were ticked. Open tasks never expire.</summary>
    public static readonly TimeSpan CompletedVisibleFor = TimeSpan.FromDays(7);

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private static string Path => System.IO.Path.Combine(AppPaths.DataDir, "todo.json");

    public static List<TodoItem> Load()
    {
        try
        {
            if (File.Exists(Path))
            {
                var items = JsonSerializer.Deserialize<List<TodoItem>>(File.ReadAllText(Path), Options) ?? new();
                // Tasks saved before dates existed get a stable date once, instead of "now" on every load.
                bool migrated = false;
                foreach (var item in items.Where(i => i.CreatedAt == default))
                {
                    item.CreatedAt = DateTime.Now;
                    migrated = true;
                }
                if (migrated) Save(items);
                return items;
            }
        }
        catch { }
        return new();
    }

    public static void Save(List<TodoItem> items)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            File.WriteAllText(Path, JsonSerializer.Serialize(items, Options));
        }
        catch { }
    }

    /// <summary>Open tasks are always shown. Completed tasks are shown for 7 days after completion.</summary>
    public static bool IsVisible(TodoItem item, DateTime now) =>
        !item.Done || (item.DoneAt ?? item.CreatedAt) > now - CompletedVisibleFor;
}

public sealed class TodoTool : AynPersonalToolBase
{
    private StackPanel _rows;
    private TextBlock _counts;
    private System.Windows.Controls.TextBox _input;

    public TodoTool() => OrderIndex = 12;

    public override string Id => "todo";
    public override string DisplayName => "To-Do List";

    public override double DesiredWidth => 560.0;
    public override double DesiredHeight => 440.0;

    // To-do list — a checked task, not a clipboard.
    public override UIElement CreateIcon(double size, Brush stroke) => FluentIcons.Create("checkbox_checked", size, stroke, filled: false);

    protected override FrameworkElement BuildView()
    {
        var root = new StackPanel { Margin = new Thickness(18, 12, 18, 6) };

        // Header: title + live counts.
        var header = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = BreaksTool.Heading("To-Do");
        header.Children.Add(title);
        _counts = new TextBlock
        {
            Foreground = ThemeTokens.Text2,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_counts, 1);
        header.Children.Add(_counts);
        root.Children.Add(header);

        // Card 1: writing area, always at the top.
        var composer = Card(new Thickness(12, 8, 8, 8));
        var composerRow = new DockPanel { LastChildFill = true };
        var inputWrap = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = ThemeTokens.ControlFill,
            Padding = new Thickness(14, 0, 14, 0),
            Height = 40,
            Margin = new Thickness(0, 0, 10, 0)
        };
        _input = new System.Windows.Controls.TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = ThemeTokens.Text,
            CaretBrush = ThemeTokens.Text,
            FontSize = 14,
            VerticalContentAlignment = VerticalAlignment.Center,
            FocusVisualStyle = null
        };
        _input.KeyDown += (_, e) => { if (e.Key == Key.Enter) Add(); };
        // Placeholder shown only while the box is empty.
        var placeholder = new TextBlock
        {
            Text = "What needs doing today?",
            Foreground = ThemeTokens.Text3,
            FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        _input.TextChanged += (_, _) => placeholder.Visibility = string.IsNullOrEmpty(_input.Text) ? Visibility.Visible : Visibility.Collapsed;
        var inputStack = new Grid();
        inputStack.Children.Add(placeholder);
        inputStack.Children.Add(_input);
        inputWrap.Child = inputStack;
        var addButton = PillButton("+  Add task", Add);
        DockPanel.SetDock(addButton, Dock.Right);
        composerRow.Children.Add(addButton);
        composerRow.Children.Add(inputWrap);
        composer.Child = composerRow;
        root.Children.Add(composer);

        // Card 2: tasks split into Open and Completed sections.
        var list = Card(new Thickness(12, 6, 10, 6));
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Height = 150,
            Padding = new Thickness(0, 0, 8, 0)
        };
        _rows = new StackPanel();
        scroll.Content = _rows;
        list.Child = scroll;
        root.Children.Add(list);

        Render();
        return root;
    }

    private static Border Card(Thickness padding) => new Border
    {
        CornerRadius = new CornerRadius(16),
        Background = ThemeTokens.Surface2,
        BorderBrush = ThemeTokens.Border,
        BorderThickness = new Thickness(1),
        Padding = padding,
        Margin = new Thickness(0, 0, 0, 10)
    };

    /// <summary>Rounded call-to-action with hover feedback. A Border is used so the radius is real, not a Button template.</summary>
    private static Border PillButton(string label, Action action)
    {
        var text = new TextBlock
        {
            Text = label,
            Foreground = ThemeTokens.AccentFg,
            FontWeight = FontWeights.SemiBold,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center
        };
        var pill = new Border
        {
            CornerRadius = new CornerRadius(20),
            Background = ThemeTokens.Accent,
            Padding = new Thickness(20, 0, 20, 0),
            Height = 40,
            Cursor = Cursors.Hand,
            Child = text
        };
        pill.MouseEnter += (_, _) => pill.Opacity = 0.85;
        pill.MouseLeave += (_, _) => pill.Opacity = 1.0;
        pill.MouseLeftButtonUp += (_, _) => action();
        return pill;
    }

    private void Render()
    {
        if (_rows == null) return;
        _rows.Children.Clear();

        var now = DateTime.Now;
        var all = TodoStore.Load();
        var open = all.Where(i => !i.Done).OrderBy(i => i.CreatedAt).ToList();
        var done = all.Where(i => i.Done && TodoStore.IsVisible(i, now)).OrderByDescending(i => i.DoneAt ?? i.CreatedAt).ToList();

        _counts.Text = $"{open.Count} open  ·  {done.Count} completed";

        if (open.Count == 0 && done.Count == 0)
        {
            _rows.Children.Add(new TextBlock
            {
                Text = "Nothing here yet. Add your first task above.",
                Foreground = ThemeTokens.Text3,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(6, 18, 6, 18)
            });
            return;
        }

        AddSection("OPEN", open.Count, null);
        foreach (var item in open) _rows.Children.Add(Row(item));

        if (done.Count > 0)
        {
            AddSection("COMPLETED", done.Count, () => { ClearDone(); });
            foreach (var item in done) _rows.Children.Add(Row(item));
        }
    }

    private void AddSection(string label, int count, Action clear)
    {
        var grid = new Grid { Margin = new Thickness(6, 12, 6, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(new TextBlock
        {
            Text = $"{label}  ·  {count}",
            Foreground = ThemeTokens.Text3,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold
        });
        if (clear != null)
        {
            var clearLink = new TextBlock
            {
                Text = "Clear",
                Foreground = ThemeTokens.Text2,
                FontSize = 11,
                Cursor = Cursors.Hand
            };
            clearLink.MouseLeftButtonUp += (_, _) => clear();
            Grid.SetColumn(clearLink, 1);
            grid.Children.Add(clearLink);
        }
        _rows.Children.Add(grid);
    }

    private Border Row(TodoItem item)
    {
        var row = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = Brushes.Transparent,
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, 6)
        };
        row.MouseEnter += (_, _) => row.Background = ThemeTokens.CardHoverFill;
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Round tick toggle.
        var tick = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            BorderThickness = new Thickness(1.5),
            BorderBrush = item.Done ? ThemeTokens.Accent : ThemeTokens.Text2,
            Background = item.Done ? ThemeTokens.Accent : Brushes.Transparent,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
            Child = new TextBlock
            {
                Text = item.Done ? "✓" : "",
                Foreground = ThemeTokens.AccentFg,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        var id = item.Id;
        tick.MouseLeftButtonUp += (_, _) => Toggle(id);
        grid.Children.Add(tick);

        // Task text + date line, both padded away from the row edge.
        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        textStack.Children.Add(new TextBlock
        {
            Text = item.Text,
            Foreground = item.Done ? ThemeTokens.Text3 : ThemeTokens.Text,
            TextDecorations = item.Done ? TextDecorations.Strikethrough : null,
            FontSize = 14,
            TextWrapping = TextWrapping.Wrap
        });
        textStack.Children.Add(new TextBlock
        {
            Text = item.Done
                ? $"Completed {(item.DoneAt ?? item.CreatedAt):ddd d MMM}"
                : $"Added {item.CreatedAt:ddd d MMM}",
            Foreground = ThemeTokens.Text3,
            FontSize = 11,
            Margin = new Thickness(0, 3, 0, 0)
        });
        Grid.SetColumn(textStack, 1);
        grid.Children.Add(textStack);

        // Remove.
        var remove = new TextBlock
        {
            Text = "×",
            Foreground = ThemeTokens.Text3,
            FontSize = 18,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(8, 0, 2, 0)
        };
        remove.MouseLeftButtonUp += (_, _) => Remove(id);
        Grid.SetColumn(remove, 2);
        grid.Children.Add(remove);

        row.Child = grid;
        return row;
    }

    private void Toggle(string id)
    {
        var items = TodoStore.Load();
        var found = items.FirstOrDefault(i => i.Id == id);
        if (found != null)
        {
            found.Done = !found.Done;
            found.DoneAt = found.Done ? DateTime.Now : null;
        }
        TodoStore.Save(items);
        Render();
    }

    private void Remove(string id)
    {
        var items = TodoStore.Load();
        items.RemoveAll(i => i.Id == id);
        TodoStore.Save(items);
        Render();
    }

    private void Add()
    {
        var text = _input?.Text?.Trim();
        if (string.IsNullOrEmpty(text)) return;
        var items = TodoStore.Load();
        items.Add(new TodoItem { Text = text, CreatedAt = DateTime.Now });
        TodoStore.Save(items);
        _input.Text = "";
        Render();
    }

    private void ClearDone()
    {
        var items = TodoStore.Load();
        items.RemoveAll(i => i.Done);
        TodoStore.Save(items);
        Render();
    }
}
