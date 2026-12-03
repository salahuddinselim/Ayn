using System.Collections.Generic;

namespace WindowsBuddy.Tools;

public class ToolConfigModel
{
	public bool CapsuleEnabled { get; set; }

	/// <summary>Chimes for Salat, breaks, water, mail and calendar. Off silences them.</summary>
	public bool NotificationSounds { get; set; } = true;

	/// <summary>Sound categories the user has switched off (see AlertChimes.Categories). Empty means all on.</summary>
	public List<string> MutedSoundCategories { get; set; } = new List<string>();

	public string PrimaryCollapsedToolId { get; set; }

	public string HoverSensitivity { get; set; }

	public bool AnimationsEnabled { get; set; }

	public string Position { get; set; }

	public string PinnedDisplay { get; set; }

	public bool StartWithWindows { get; set; }

	public string OpenOn { get; set; }

	public int HoverDelayMs { get; set; }

	public int DockVersion { get; set; }

	public List<ToolItemConfig> Tools { get; set; }

	public ToolConfigModel()
	{
		CapsuleEnabled = true;
		PrimaryCollapsedToolId = "time";
		HoverSensitivity = "normal";
		AnimationsEnabled = true;
		Position = "center";
		PinnedDisplay = "primary";
		StartWithWindows = false;
		OpenOn = NotchOpenTriggerRules.DefaultStored;
		HoverDelayMs = -1;
		Tools = new List<ToolItemConfig>();
	}
}
