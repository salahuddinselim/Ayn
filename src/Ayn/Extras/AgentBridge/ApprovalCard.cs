using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.Extras.AgentBridge;

/// <summary>
/// Small topmost card under the notch: "Claude Code wants to run …" with Allow and Deny. One card per request.
/// Closing it without a choice (or after the wait runs out) leaves the decision to Claude's own prompt.
/// </summary>
public sealed class ApprovalCard : Window
{
    private static readonly List<ApprovalCard> Open = new();

    private readonly string _id;
    private readonly DispatcherTimer _timer;
    private int _secondsLeft;
    private bool _answered;
    private readonly TextBlock _countdown;

    private ApprovalCard(AgentRequest request)
    {
        _id = request.Id;
        _secondsLeft = (int)AgentBridgeServer.DecisionWait.TotalSeconds;

        Width = 380;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        AllowsTransparency = false;
        Background = ThemeTokens.Surface;
        Title = "Ayn approval";
        SizeToContent = SizeToContent.Height;

        var title = new TextBlock
        {
            Text = request.Agent + " wants to run " + request.Tool,
            FontWeight = FontWeights.SemiBold,
            FontSize = 14,
            Foreground = ThemeTokens.Text,
            TextWrapping = TextWrapping.Wrap,
        };
        var detail = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(request.Summary) ? "(no details)" : request.Summary,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Foreground = ThemeTokens.Text2,
            TextWrapping = TextWrapping.Wrap,
            MaxHeight = 90,
            Margin = new Thickness(0, 6, 0, 0),
        };
        _countdown = new TextBlock
        {
            FontSize = 11,
            Foreground = ThemeTokens.Text3,
            Margin = new Thickness(0, 8, 0, 0),
        };

        var allow = MakeButton("Allow", ThemeTokens.Accent, ThemeTokens.AccentFg);
        allow.Click += (_, _) => Answer("allow");
        var deny = MakeButton("Deny", ThemeTokens.Surface2, ThemeTokens.Text);
        deny.Click += (_, _) => Answer("deny");

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(deny);
        buttons.Children.Add(allow);

        var stack = new StackPanel { Margin = new Thickness(16) };
        stack.Children.Add(title);
        stack.Children.Add(detail);
        stack.Children.Add(_countdown);
        stack.Children.Add(buttons);
        Content = stack;

        Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
        Top = 60 + Open.Count * 8;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) =>
        {
            _secondsLeft--;
            if (_secondsLeft <= 0)
            {
                Close();
                return;
            }
            _countdown.Text = "Claude will ask in its own window in " + _secondsLeft + " s";
        };
        _countdown.Text = "Claude will ask in its own window in " + _secondsLeft + " s";
        Closed += (_, _) =>
        {
            _timer.Stop();
            Open.Remove(this);
        };
    }

    /// <summary>Shows the card for one request. Safe to call on the UI thread only.</summary>
    public static void Show(AgentRequest request)
    {
        var card = new ApprovalCard(request);
        Open.Add(card);
        card.Show();
        card._timer.Start();
    }

    private void Answer(string decision)
    {
        if (_answered) return;
        _answered = true;
        AgentBridgeServer.Instance.Decide(_id, decision);
        Close();
    }

    private static Button MakeButton(string text, Brush background, Brush foreground)
    {
        return new Button
        {
            Content = text,
            Width = 84,
            Height = 30,
            Margin = new Thickness(8, 0, 0, 0),
            Background = background,
            Foreground = foreground,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand,
        };
    }
}
