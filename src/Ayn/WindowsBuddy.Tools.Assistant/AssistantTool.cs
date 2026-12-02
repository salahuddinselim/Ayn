using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Ayn.Agent;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.BuddyCapsule.UI;
using WindowsBuddy.Extras;
using WindowsBuddy.Core;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Services;

namespace WindowsBuddy.Tools.Assistant;

/// <summary>
/// Chat tab for the local AI agent. Opt-in: it is not in the default dock order.
/// The agent and the chat database are created on first use, never while the tab is only built.
/// All logic lives in <see cref="ChatController"/>; this class only renders its state.
/// </summary>
public sealed class AssistantTool : IBuddyTool
{
    private ChatController _chat;
    private TextBlock _status;
    private StackPanel _list;
    private StackPanel _thread;
    private ScrollViewer _threadScroll;
    private TextBox _input;
    private Border _sendButton;
    private TextBlock _sendText;
    private TextBlock _title;
    private Border _retryButton;
    private Border _deleteButton;
    private bool _confirmingDelete;
    private TextBlock _liveReply;
    private Grid _root;
    private Dispatcher _ui;

    public string Id => "assistant";
    public string DisplayName => "Assistant";
    public ToolCategory Category => ToolCategory.Productivity;
    public bool IsEnabled { get; set; }
    public int OrderIndex { get; set; }
    public bool HasCollapsedBadge => false;
    public bool IsInitialized { get; private set; }
    public bool RequiresNetwork => false;
    public ToolState State { get; private set; }
    public double DesiredWidth => 752.0;
    public double DesiredHeight => 352.0;

    public CollapsedBadgeData GetCollapsedBadge() => null;
    public UIElement CreateIcon(double size, Brush stroke) => FluentIcons.Create("chat", size, stroke, filled: false);
    public UIElement GetHeaderActions() => null;

    public void Initialize()
    {
        IsInitialized = true;
    }

    public void OnActivated()
    {
        State = ToolState.Active;
        EnsureChat();
        if (_chat.State == ChatState.Empty)
        {
            var recent = _chat.Conversations().FirstOrDefault();
            if (recent is not null) _chat.OpenConversation(recent.Id);
        }
        Refresh();
    }

    public void OnDeactivated()
    {
        State = ToolState.Idle;
    }

    public void Shutdown()
    {
        if (_chat is not null)
        {
            var disposing = _chat.DisposeAsync().AsTask();
            disposing.Wait(TimeSpan.FromSeconds(3));
            _chat = null;
        }
        IsInitialized = false;
    }

    public UIElement CreateView()
    {
        if (_root is not null) return _root;
        _ui = Dispatcher.CurrentDispatcher;

        _root = new Grid { Margin = new Thickness(14) };
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left: conversation list.
        var left = new DockPanel();
        var newButton = BuddyKit.TextButton("New chat", () => { EnsureChat(); _chat.NewConversation(); Refresh(); });
        DockPanel.SetDock(newButton, Dock.Top);
        left.Children.Add(newButton);
        var listScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _list = new StackPanel();
        listScroll.Content = _list;
        left.Children.Add(listScroll);
        Grid.SetColumn(left, 0);
        _root.Children.Add(left);

        // Right: header, thread, composer.
        var right = new DockPanel();
        Grid.SetColumn(right, 2);
        _root.Children.Add(right);

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _title = BuddyTheme.Text("Assistant", 14.0, BuddyTheme.Text100, FontWeights.Medium);
        header.Children.Add(_title);
        _retryButton = BuddyKit.TextButton("Retry", () => { if (_chat is not null) RunAsync(_chat.RetryAsync()); });
        _retryButton.Visibility = Visibility.Collapsed;
        Grid.SetColumn(_retryButton, 1);
        header.Children.Add(_retryButton);
        _deleteButton = BuddyKit.TextButton("Delete chat", OnDeleteClicked);
        Grid.SetColumn(_deleteButton, 2);
        header.Children.Add(_deleteButton);
        DockPanel.SetDock(header, Dock.Top);
        right.Children.Add(header);

        _status = BuddyTheme.Text("", 11.5, BuddyTheme.Text50, FontWeights.Normal);
        _status.Margin = new Thickness(0, 4, 0, 6);
        DockPanel.SetDock(_status, Dock.Top);
        right.Children.Add(_status);

        var composer = new Grid();
        composer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        composer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _input = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 34,
            MaxHeight = 90,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = Brushes.Transparent,
            Foreground = BuddyTheme.Text100,
            BorderBrush = BuddyTokens.BorderDefaultBrush,
            CaretBrush = BuddyTheme.Text100,
            Padding = new Thickness(8, 6, 8, 6)
        };
        _input.PreviewKeyDown += OnInputKeyDown;
        composer.Children.Add(_input);
        _sendText = BuddyTheme.Text("Send", 12.5, BuddyTheme.Text100, FontWeights.Medium);
        _sendButton = new Border
        {
            Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(14, 8, 14, 8),
            CornerRadius = new CornerRadius(8),
            Background = BuddyTokens.ButtonSecondarySurfaceBrush,
            Cursor = Cursors.Hand,
            Child = _sendText
        };
        _sendButton.MouseLeftButtonUp += (_, _) => OnSendOrStop();
        Grid.SetColumn(_sendButton, 1);
        composer.Children.Add(_sendButton);
        DockPanel.SetDock(composer, Dock.Bottom);
        right.Children.Add(composer);

        _thread = new StackPanel();
        _threadScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _thread
        };
        right.Children.Add(_threadScroll);

        Refresh();
        return _root;
    }

    private void EnsureChat()
    {
        if (_chat is not null) return;
        var store = new ChatStore(System.IO.Path.Combine(AppPaths.DataDir, "agent", "chat.db"));
        _chat = new ChatController(store, ct => AssistantChatAdapter.CreateAsync(ct));
        _chat.Changed += () => _ui?.BeginInvoke(new Action(Refresh));
        _chat.TokenReceived += token => _ui?.BeginInvoke(new Action(() => AppendLive(token)));
    }

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
        {
            e.Handled = true;   // Enter sends; Shift+Enter inserts a newline.
            OnSendOrStop();
        }
    }

    private void OnSendOrStop()
    {
        if (_chat is null) EnsureChat();
        if (_chat.State == ChatState.Generating || _chat.State == ChatState.Initializing)
        {
            _chat.StopGeneration();
            return;
        }
        var text = _input.Text;
        if (string.IsNullOrWhiteSpace(text)) return;
        _input.Clear();
        RunAsync(_chat.SendAsync(text));
    }

    private void OnDeleteClicked()
    {
        if (_chat is null || _chat.CurrentConversationId is null) return;
        if (!_confirmingDelete)
        {
            _confirmingDelete = true;
            Refresh();
            return;
        }
        _confirmingDelete = false;
        _chat.DeleteConversation(_chat.CurrentConversationId);
        Refresh();
    }

    private async void RunAsync(Task<bool> turn)
    {
        try { await turn; }
        catch (Exception ex) { TransactionLogger.Warn("Assistant turn failed: " + ex.GetType().Name); }
        finally { _ui?.BeginInvoke(new Action(Refresh)); }
    }

    private void AppendLive(string token)
    {
        if (_liveReply is null) return;
        _liveReply.Text += token;
        ScrollToEndIfAtBottom();
    }

    private void Refresh()
    {
        if (_root is null) return;
        var state = _chat?.State ?? ChatState.Empty;
        bool busy = state == ChatState.Initializing || state == ChatState.Generating;

        _sendText.Text = busy ? "Stop" : "Send";
        _input.IsEnabled = !busy;
        _retryButton.Visibility = state == ChatState.Failed ? Visibility.Visible : Visibility.Collapsed;
        _deleteButton.Visibility = _chat?.CurrentConversationId is null ? Visibility.Collapsed : Visibility.Visible;
        _deleteButton.ToolTip = _confirmingDelete ? "Press again to delete this chat" : "Delete this chat";
        ((TextBlock)_deleteButton.Child).Text = _confirmingDelete ? "Confirm delete" : "Delete chat";
        _status.Text = StatusText(state);
        _status.Foreground = state == ChatState.Failed || state == ChatState.PersistenceFailed
            ? BuddyTokens.DangerRedBrush
            : BuddyTheme.Text50;

        RenderList();
        RenderThread(state);
    }

    private string StatusText(ChatState state) => state switch
    {
        ChatState.Empty => "Create a new chat to begin.",
        ChatState.Ready => "Ready." + (WindowsBuddy.Extras.AiModels.AppInference.Runtime.FallbackReason is { } fallback ? " " + fallback : ""),
        ChatState.Initializing => "Starting the AI agent. Your message is saved and will be sent.",
        ChatState.Generating => "Writing the reply…",
        ChatState.Cancelled => "Stopped. The partial reply was kept.",
        ChatState.Failed => _chat?.LastError ?? "The reply failed. Press Retry.",
        ChatState.PersistenceFailed => _chat?.LastError ?? "Local history could not be saved.",
        _ => ""
    };

    private void RenderList()
    {
        _list.Children.Clear();
        var currentId = _chat?.CurrentConversationId;
        var items = _chat is null ? Enumerable.Empty<ChatConversation>() : _chat.Conversations();
        foreach (var conv in items.Take(50))
        {
            var id = conv.Id;
            var label = new TextBlock
            {
                Text = conv.Title,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = id == currentId ? BuddyTheme.Text100 : BuddyTheme.Text50,
                FontSize = 12.5,
                Margin = new Thickness(8, 6, 8, 6)
            };
            var row = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = id == currentId ? BuddyTokens.ListRowHoverBrush : Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = label
            };
            row.MouseLeftButtonUp += (_, _) =>
            {
                _confirmingDelete = false;
                _chat.OpenConversation(id);
                Refresh();
            };
            _list.Children.Add(row);
        }
        if (!items.Any())
            _list.Children.Add(BuddyTheme.Text("No chats yet.", 11.5, BuddyTheme.Text50, FontWeights.Normal));
    }

    private void RenderThread(ChatState state)
    {
        bool atBottom = _threadScroll.VerticalOffset >= _threadScroll.ScrollableHeight - 24;
        _thread.Children.Clear();
        _liveReply = null;

        if (_chat is null || _chat.CurrentConversationId is null)
        {
            _thread.Children.Add(Hint("Create a chat or pick one on the left."));
            return;
        }

        var messages = _chat.Messages;
        if (messages.Count == 0)
        {
            _thread.Children.Add(Hint("No messages yet. Type a question below and press Enter."));
            return;
        }

        foreach (var m in messages)
        {
            bool user = m.Role == "user";
            var text = BuddyTheme.Text(m.Content, 13.0, BuddyTheme.Text92, FontWeights.Normal);
            text.TextWrapping = TextWrapping.Wrap;
            text.MaxWidth = 430;
            var bubble = new Border
            {
                Background = user ? BuddyTheme.CardFillHover : BuddyTheme.CardFill,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(user ? 60 : 0, 4, user ? 0 : 60, 4),
                HorizontalAlignment = user ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                Child = text
            };
            if (m.Status == "cancelled" || m.Status == "failed")
            {
                text.Foreground = BuddyTheme.Text50;
                text.Text += m.Status == "cancelled" ? "\n— stopped" : "\n— failed";
            }
            _thread.Children.Add(bubble);
        }

        if (state == ChatState.Generating)
        {
            _liveReply = BuddyTheme.Text("", 13.0, BuddyTheme.Text92, FontWeights.Normal);
            _liveReply.TextWrapping = TextWrapping.Wrap;
            _liveReply.MaxWidth = 430;
            _thread.Children.Add(new Border
            {
                Background = BuddyTheme.CardFill,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 4, 60, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = _liveReply
            });
        }
        else if (state == ChatState.Initializing)
        {
            _thread.Children.Add(Hint("Starting the AI agent…"));
        }

        if (atBottom) ScrollToEndIfAtBottom(force: true);
    }

    private TextBlock Hint(string text) => BuddyTheme.Text(text, 12.0, BuddyTheme.Text50, FontWeights.Normal);

    private void ScrollToEndIfAtBottom(bool force = false)
    {
        if (force || _threadScroll.VerticalOffset >= _threadScroll.ScrollableHeight - 24)
            _threadScroll.ScrollToEnd();
    }
}
