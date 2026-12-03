using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Core;
using WindowsBuddy.Tools;

namespace WindowsBuddy.Tools.Files;

/// <summary>
/// One Convert widget with two modes: Photos (images to JPG, PNG, PDF and more) and Documents (PDF, DOCX, XLSX and more).
/// It hosts the two existing converters, so their engines and settings are unchanged. Only one mode is shown at a time.
/// It keeps the "files" id, so the dock, home widgets and saved layouts that refer to it still work.
/// </summary>
public sealed class ConvertTool : IBuddyTool, IFileDropTarget, IEscapeAware
{
    private enum Mode { Photos, Documents }

    private FilesConverterTool _photos;
    private WindowsBuddy.Tools.Personal.DocConvertTool _docs;
    private Mode _mode = Mode.Photos;
    private bool _active;
    private Grid _root;
    private Border _host;
    private Border _photosTab;
    private Border _docsTab;
    private TextBlock _photosText;
    private TextBlock _docsText;

    private FilesConverterTool Photos => _photos ??= new FilesConverterTool();
    private WindowsBuddy.Tools.Personal.DocConvertTool Docs => _docs ??= new WindowsBuddy.Tools.Personal.DocConvertTool();
    private IBuddyTool Current => _mode == Mode.Photos ? (IBuddyTool)Photos : Docs;

    public string Id => "files";
    public string DisplayName => "Convert";
    public ToolCategory Category => ToolCategory.Productivity;
    public bool IsEnabled { get; set; } = true;
    public int OrderIndex { get; set; }
    public bool HasCollapsedBadge => false;
    public bool IsInitialized { get; private set; }
    public bool RequiresNetwork => false;
    public ToolState State { get; private set; }
    public double DesiredWidth => Current.DesiredWidth;
    public double DesiredHeight => Current.DesiredHeight + 36;

    public CollapsedBadgeData GetCollapsedBadge() => null;
    public UIElement CreateIcon(double size, Brush stroke) => Photos.CreateIcon(size, stroke);
    public UIElement GetHeaderActions() => null;

    public void Initialize()
    {
        IsInitialized = true;
    }

    public void Shutdown()
    {
        _photos?.Shutdown();
        _docs?.Shutdown();
        IsInitialized = false;
    }

    public void OnActivated()
    {
        _active = true;
        State = ToolState.Active;
        Current.OnActivated();
    }

    public void OnDeactivated()
    {
        _active = false;
        State = ToolState.Idle;
        Current.OnDeactivated();
    }

    public UIElement CreateView()
    {
        if (_root != null) return _root;

        _root = new Grid { Margin = new Thickness(0, 0, 0, 0) };
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
        _photosText = new TextBlock { Text = "Photos", FontSize = 12.5, FontWeight = FontWeights.SemiBold };
        _docsText = new TextBlock { Text = "Documents", FontSize = 12.5, FontWeight = FontWeights.SemiBold };
        _photosTab = Tab(_photosText, () => Switch(Mode.Photos));
        _docsTab = Tab(_docsText, () => Switch(Mode.Documents));
        tabs.Children.Add(_photosTab);
        tabs.Children.Add(_docsTab);
        Grid.SetRow(tabs, 0);
        _root.Children.Add(tabs);

        _host = new Border();
        Grid.SetRow(_host, 1);
        _root.Children.Add(_host);

        _host.Child = Current.CreateView();
        Paint();
        return _root;
    }

    /// <summary>Shows the Photos mode. Used by the home widget's "Photos" action.</summary>
    public void ShowPhotos() => Switch(Mode.Photos);

    /// <summary>Home widget: adds files to the photo converter and selects an output format.</summary>
    public void AddFiles(string[] paths)
    {
        ShowPhotos();
        Photos.AddFiles(paths);
    }

    /// <summary>Home widget: picks an output format in the photo converter.</summary>
    public void SelectWidgetFormat(string format)
    {
        ShowPhotos();
        Photos.SelectWidgetFormat(format);
    }

    private Border Tab(TextBlock label, Action onClick)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand,
            Child = label,
        };
        border.MouseLeftButtonUp += (_, _) => onClick();
        return border;
    }

    private void Switch(Mode mode)
    {
        if (_mode == mode && _host?.Child != null) return;
        if (_active) Current.OnDeactivated();
        _mode = mode;
        if (_host != null)
        {
            _host.Child = Current.CreateView();
        }
        if (_active) Current.OnActivated();
        Paint();
    }

    /// <summary>The selected mode is filled with the accent colour; the other mode is plain.</summary>
    private void Paint()
    {
        if (_photosTab == null) return;
        bool photos = _mode == Mode.Photos;
        _photosTab.Background = photos ? ThemeTokens.AccentStrong : ThemeTokens.Surface2;
        _docsTab.Background = photos ? ThemeTokens.Surface2 : ThemeTokens.AccentStrong;
        _photosText.Foreground = photos ? ThemeTokens.AccentFg : ThemeTokens.Text2;
        _docsText.Foreground = photos ? ThemeTokens.Text2 : ThemeTokens.AccentFg;
    }

    public void OnFileDragOver(bool over)
    {
        if (_mode == Mode.Photos && _photos is IFileDropTarget photoTarget) photoTarget.OnFileDragOver(over);
    }

    public void OnFilesDropped(string[] paths)
    {
        if (_mode == Mode.Photos && _photos is IFileDropTarget photoTarget) photoTarget.OnFilesDropped(paths);
    }

    public bool HandleEscape()
    {
        return Current is IEscapeAware escape && escape.HandleEscape();
    }
}
