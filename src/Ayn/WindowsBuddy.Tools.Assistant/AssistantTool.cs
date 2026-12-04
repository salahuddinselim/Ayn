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
using WindowsBuddy.Extras.AiModels;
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
    /// <summary>Starter questions for an empty chat. Each one is sent as a normal message.</summary>
    private static readonly string[] Suggestions =
    {
        "What's on my calendar today?",
        "amar kalendar ki ace?",   // Banglish: "what is on my calendar?"
        "Summarize my latest mail",
        "How long was my screen time today?",
    };

    /// <summary>The Assistant tool in this app. Voice answers are saved to its chat, so they are read there, not in a popup.</summary>
    public static AssistantTool Instance { get; private set; }

    public AssistantTool()
    {
        Instance = this;
    }

    /// <summary>Saves a spoken question and its answer to the chat. Used by the voice assistant.</summary>
    public static bool RecordVoiceExchange(string heard, string reply)
    {
        var tool = Instance;
        if (tool == null || string.IsNullOrWhiteSpace(heard)) return false;
        tool.EnsureChat();
        return tool._chat.RecordExchange(heard.Trim(), reply ?? "");
    }

    private ChatController _chat;
    private TextBlock _status;
    private Border _statusDot;
    private StackPanel _list;
    private StackPanel _thread;
    private ScrollViewer _threadScroll;
    private TextBox _input;
    private TextBlock _placeholder;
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
    // The dock and Modules page already call this module "bot": it is a local AI assistant, not a chat room.
    public UIElement CreateIcon(double size, Brush stroke) => FluentIcons.Create("bot", size, stroke, filled: false);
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

        // This view scrolls its own parts (the chat list and the thread). Without this tag the notch wraps the whole
        // grid in an outer scroller, so New chat and the chat list scroll away with a long conversation.
        _root = new Grid { Margin = new Thickness(12, 10, 12, 10), Tag = "NoOuterScroll" };
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left: the list of chats, with one clear way to start a new one.
        var left = new DockPanel();
        var newChat = new Border
        {
            Background = ThemeTokens.AccentStrong,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 10, 7),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 0, 10),
            Child = new TextBlock
            {
                Text = "+  New chat",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeTokens.AccentFg,
                HorizontalAlignment = HorizontalAlignment.Center,
            },
        };
        newChat.MouseLeftButtonUp += (_, _) => { EnsureChat(); _confirmingDelete = false; _chat.NewConversation(); _input.Focus(); Refresh(); };
        DockPanel.SetDock(newChat, Dock.Top);
        left.Children.Add(newChat);
        var listScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _list = new StackPanel();
        listScroll.Content = _list;
        left.Children.Add(listScroll);
        Grid.SetColumn(left, 0);
        _root.Children.Add(left);

        // A thin divider between the chat list and the conversation.
        var divider = new Border { Background = ThemeTokens.Rule, Margin = new Thickness(10, 0, 10, 0) };
        Grid.SetColumn(divider, 1);
        _root.Children.Add(divider);

        // Right: title and status, the conversation, then the composer.
        var right = new DockPanel();
        Grid.SetColumn(right, 2);
        _root.Children.Add(right);

        var header = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 8) };
        _deleteButton = BuddyKit.TextButton("Delete chat", OnDeleteClicked);
        DockPanel.SetDock(_deleteButton, Dock.Right);
        header.Children.Add(_deleteButton);
        _retryButton = BuddyKit.TextButton("Retry", () => { if (_chat is not null) RunAsync(_chat.RetryAsync()); });
        _retryButton.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(_retryButton, Dock.Right);
        header.Children.Add(_retryButton);
        var titleBlock = new StackPanel();
        _title = new TextBlock
        {
            Text = "Ask Ayn",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var statusRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        _statusDot = new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 4, 6, 0) };
        _status = new TextBlock { FontSize = 11, Foreground = ThemeTokens.Text2, TextTrimming = TextTrimming.CharacterEllipsis };
        statusRow.Children.Add(_statusDot);
        statusRow.Children.Add(_status);
        titleBlock.Children.Add(_title);
        titleBlock.Children.Add(statusRow);
        header.Children.Add(titleBlock);
        DockPanel.SetDock(header, Dock.Top);
        right.Children.Add(header);

        // Composer: a rounded field with a placeholder, and a send button on the right.
        var composer = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var field = new Grid { Background = ThemeTokens.Surface2 };
        var fieldBorder = new Border { CornerRadius = new CornerRadius(10), Background = ThemeTokens.Surface2, Child = field, ClipToBounds = true };
        _input = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 36,
            MaxHeight = 90,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = ThemeTokens.Text,
            CaretBrush = ThemeTokens.Text,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(12, 8, 12, 8),
        };
        _input.PreviewKeyDown += OnInputKeyDown;
        _input.TextChanged += (_, _) => UpdatePlaceholder();
        field.Children.Add(_input);
        _placeholder = new TextBlock
        {
            Text = "English, Bangla or Banglish — ask about your PC, mail, calendar…",
            FontSize = 13,
            Foreground = ThemeTokens.Text3,
            Margin = new Thickness(13, 9, 12, 0),
            IsHitTestVisible = false,
        };
        field.Children.Add(_placeholder);
        row.Children.Add(fieldBorder);
        _sendText = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.AccentFg };
        _sendButton = new Border
        {
            Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(16, 8, 16, 8),
            CornerRadius = new CornerRadius(10),
            Background = ThemeTokens.AccentStrong,
            VerticalAlignment = VerticalAlignment.Stretch,
            Cursor = Cursors.Hand,
            Child = _sendText,
        };
        _sendButton.MouseLeftButtonUp += (_, _) => OnSendOrStop();
        Grid.SetColumn(_sendButton, 1);
        row.Children.Add(_sendButton);
        composer.Children.Add(row);
        composer.Children.Add(new TextBlock
        {
            Text = "Enter sends · Shift+Enter for a new line · Answers are made on this PC",
            FontSize = 10.5,
            Foreground = ThemeTokens.Text3,
            Margin = new Thickness(2, 6, 0, 0),
        });
        DockPanel.SetDock(composer, Dock.Bottom);
        right.Children.Add(composer);

        _thread = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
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
        store.UseProtection(new ChatContentProtection());
        try { store.ProtectLegacyMessages(); }
        catch (Exception ex) { TransactionLogger.Warn("Chat history encryption skipped: " + ex.GetType().Name); }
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

        _confirmingDelete = false;
        RunAsync(SendOrRunCommandAsync(text));
    }

    /// <summary>
    /// Commands first, then the chat model. The same router serves typed and spoken text, so a command in English,
    /// Bangla or Banglish ("whatsapp kholo", "amar nam likho", "pc lock koro") is carried out here and its reply is
    /// recorded in the chat. Only ordinary messages reach the model, so a command never gets a made-up answer.
    /// </summary>
    private async Task<bool> SendOrRunCommandAsync(string text)
    {
        var reply = await AssistantRequestRouter.TryRunAsync(text, UserMemoryService.Store,
            WindowsPcActions.Instance, NotesNoteWriter.Instance);

        if (reply is null) return await _chat.SendAsync(text);
        if (_chat.RecordExchange(text, reply)) return true;
        _ui?.BeginInvoke(new Action(() => _status.Text = reply));
        return false;
    }

    /// <summary>
    /// Sends a starter question through the same router as typed input, so even a suggestion that names a
    /// tool is answered from real data rather than guessed by the model.
    /// </summary>
    private void SendSuggestion(string text)
    {
        EnsureChat();
        if (_chat.CurrentConversationId is null) _chat.NewConversation();
        RunAsync(SendOrRunCommandAsync(text));
        Refresh();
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

    private void UpdatePlaceholder()
    {
        if (_placeholder is null) return;
        _placeholder.Visibility = string.IsNullOrEmpty(_input.Text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Refresh()
    {
        if (_root is null) return;
        var state = _chat?.State ?? ChatState.Empty;
        bool busy = state == ChatState.Initializing || state == ChatState.Generating;

        _sendText.Text = busy ? "Stop" : "Send";
        _sendText.Foreground = busy ? ThemeTokens.AccentFg : ThemeTokens.AccentFg;
        _sendButton.Background = busy ? ThemeTokens.Danger : ThemeTokens.AccentStrong;
        _input.IsEnabled = !busy;
        _retryButton.Visibility = state == ChatState.Failed ? Visibility.Visible : Visibility.Collapsed;
        _deleteButton.Visibility = _chat?.CurrentConversationId is null ? Visibility.Collapsed : Visibility.Visible;
        _deleteButton.ToolTip = _confirmingDelete ? "Press again to delete this chat" : "Delete this chat";
        ((TextBlock)_deleteButton.Child).Text = _confirmingDelete ? "Confirm delete" : "Delete chat";
        _title.Text = CurrentTitle();
        _status.Text = StatusText(state);
        _status.Foreground = state == ChatState.Failed || state == ChatState.PersistenceFailed
            ? ThemeTokens.Danger
            : ThemeTokens.Text2;
        _statusDot.Background = StatusColor(state);
        UpdatePlaceholder();

        RenderList();
        RenderThread(state);
    }

    private string CurrentTitle()
    {
        if (_chat?.CurrentConversationId is null) return "Ask Ayn";
        var conv = _chat.Conversations().FirstOrDefault(c => c.Id == _chat.CurrentConversationId);
        return string.IsNullOrWhiteSpace(conv?.Title) ? "New chat" : conv.Title;
    }

    private static Brush StatusColor(ChatState state) => state switch
    {
        ChatState.Ready => ThemeTokens.Success,
        ChatState.Initializing or ChatState.Generating => ThemeTokens.Warning,
        ChatState.Failed or ChatState.PersistenceFailed => ThemeTokens.Danger,
        _ => ThemeTokens.Text3,
    };

    private string StatusText(ChatState state) => state switch
    {
        ChatState.Empty => "No chat open",
        ChatState.Ready => "Ready" + (WindowsBuddy.Extras.AiModels.AppInference.Runtime.FallbackReason is { } fallback ? " · " + fallback : ""),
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
            bool selected = id == currentId;
            var label = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(conv.Title) ? "Untitled chat" : conv.Title,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = selected ? ThemeTokens.Text : ThemeTokens.Text2,
                FontSize = 12.5,
                FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
            };
            var row = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = selected ? ThemeTokens.Surface3 : Brushes.Transparent,
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 1, 0, 1),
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
            _list.Children.Add(new TextBlock
            {
                Text = "No chats yet. Start one above.",
                FontSize = 11.5,
                Foreground = ThemeTokens.Text3,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 6, 0, 0),
            });
    }

    private void RenderThread(ChatState state)
    {
        bool atBottom = _threadScroll.VerticalOffset >= _threadScroll.ScrollableHeight - 24;
        _thread.Children.Clear();
        _liveReply = null;

        if (_chat is null || _chat.CurrentConversationId is null)
        {
            _thread.Children.Add(EmptyState("Pick a chat on the left, or start a new one."));
            return;
        }

        var messages = _chat.Messages;
        if (messages.Count == 0)
        {
            _thread.Children.Add(EmptyState(null));
            return;
        }

        foreach (var m in messages)
        {
            bool user = m.Role == "user";
            var text = new TextBlock
            {
                Text = m.Content,
                FontSize = 13,
                Foreground = ThemeTokens.Text,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19,
            };
            if (m.Status == "cancelled" || m.Status == "failed")
            {
                text.Foreground = ThemeTokens.Text2;
                text.Text += m.Status == "cancelled" ? "\n— stopped" : "\n— failed";
            }
            _thread.Children.Add(Bubble(text, user));
        }

        if (state == ChatState.Generating)
        {
            _liveReply = new TextBlock { Text = "", FontSize = 13, Foreground = ThemeTokens.Text, TextWrapping = TextWrapping.Wrap, LineHeight = 19 };
            _thread.Children.Add(Bubble(_liveReply, user: false));
        }
        else if (state == ChatState.Initializing)
        {
            _thread.Children.Add(Hint("Starting the AI agent…"));
        }

        if (atBottom) ScrollToEndIfAtBottom(force: true);
    }

    /// <summary>A message bubble: the user's on the right in the accent tint, the assistant's on the left on a card.</summary>
    private static UIElement Bubble(TextBlock text, bool user)
    {
        text.MaxWidth = 430;
        var content = new StackPanel();
        if (!user)
        {
            content.Children.Add(new TextBlock
            {
                Text = "Ayn",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeTokens.Text3,
                Margin = new Thickness(0, 0, 0, 2),
            });
        }
        content.Children.Add(text);
        return new Border
        {
            Background = user ? ThemeTokens.AccentSoft : ThemeTokens.Surface2,
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12, 8, 12, 9),
            Margin = new Thickness(user ? 70 : 0, 4, user ? 0 : 70, 4),
            HorizontalAlignment = user ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            Child = content,
        };
    }

    /// <summary>
    /// What an empty chat shows: a short greeting and three starter questions. With a message, it is only a line
    /// saying where to start.
    /// </summary>
    private UIElement EmptyState(string message)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 22, 0, 0) };
        if (message is not null)
        {
            panel.Children.Add(Hint(message));
            return panel;
        }
        panel.Children.Add(new TextBlock
        {
            Text = "How can I help?",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeTokens.Text,
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Ask about your day. Everything runs on this PC.",
            FontSize = 12,
            Foreground = ThemeTokens.Text2,
            Margin = new Thickness(0, 3, 0, 12),
        });
        foreach (var suggestion in Suggestions)
        {
            var text = suggestion;
            var chip = new Border
            {
                Background = ThemeTokens.Surface2,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 7, 12, 7),
                Margin = new Thickness(0, 0, 0, 6),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock { Text = text, FontSize = 12.5, Foreground = ThemeTokens.Text },
            };
            chip.MouseLeftButtonUp += (_, _) => SendSuggestion(text);
            panel.Children.Add(chip);
        }
        return panel;
    }

    private TextBlock Hint(string text) => new TextBlock
    {
        Text = text,
        FontSize = 12,
        Foreground = ThemeTokens.Text3,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 8, 0, 0),
    };

    private void ScrollToEndIfAtBottom(bool force = false)
    {
        if (force || _threadScroll.VerticalOffset >= _threadScroll.ScrollableHeight - 24)
            _threadScroll.ScrollToEnd();
    }
}
