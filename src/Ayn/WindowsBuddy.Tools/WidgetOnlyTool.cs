using System.Windows;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;

namespace WindowsBuddy.Tools;

/// <summary>
/// Stands in for a Home widget that has no dock tab of its own (for example Now Playing or Water), so the widget picker
/// can list it. It is only ever shown in the picker and placed on Home. It is never opened as a tab.
/// </summary>
public sealed class WidgetOnlyTool : IBuddyTool
{
    public WidgetOnlyTool(string id)
    {
        Id = id;
    }

    public string Id { get; }

    public string DisplayName => HomeWidgetCard.Name(Id);

    public ToolCategory Category => ToolCategory.Core;

    public bool IsEnabled { get => true; set { } }

    public int OrderIndex { get; set; }

    public bool HasCollapsedBadge => false;

    public bool IsInitialized => true;

    public bool RequiresNetwork => false;

    public ToolState State => ToolState.Idle;

    public double DesiredWidth => 680.0;

    public double DesiredHeight => 352.0;

    public CollapsedBadgeData GetCollapsedBadge() => null;

    public UIElement CreateIcon(double size, Brush stroke) => FluentIcons.Create("home", size, stroke, filled: false);

    public UIElement CreateView() => null;

    public void OnActivated()
    {
    }

    public void OnDeactivated()
    {
    }

    public void Initialize()
    {
    }

    public void Shutdown()
    {
    }

    public UIElement GetHeaderActions() => null;
}
