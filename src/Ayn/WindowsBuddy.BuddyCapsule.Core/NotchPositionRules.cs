using System;

namespace WindowsBuddy.BuddyCapsule.Core;

/// <summary>
/// Placement math for the Position setting (Left, Center, Right). No WPF here, so it is unit-tested directly.
/// </summary>
public static class NotchPositionRules
{
	/// <summary>Space between the resting notch and the screen edge at Left or Right.</summary>
	public const double EdgeGap = 16.0;

	/// <summary>Left edge (device pixels) of the notch window of <paramref name="windowWidth"/> in the work area.</summary>
	public static int WindowX(string position, int workLeft, int workRight, int windowWidth)
	{
		switch (position)
		{
		case "Left":
			return workLeft;
		case "Right":
			return workRight - windowWidth;
		default:
			return workLeft + (workRight - workLeft - windowWidth) / 2;
		}
	}

	/// <summary>
	/// How far the centred resting card must slide so its outer edge sits <see cref="EdgeGap"/> from the window
	/// edge: negative for Left, positive for Right, 0 for Center. <paramref name="sideMargin"/> is the space
	/// between the window edge and the card's container.
	/// </summary>
	public static double RestingShift(string position, double containerWidth, double cardWidth, double sideMargin)
	{
		if (position != "Left" && position != "Right")
		{
			return 0.0;
		}
		if (double.IsNaN(cardWidth) || double.IsNaN(containerWidth) || cardWidth <= 0.0 || containerWidth <= 0.0)
		{
			return 0.0;
		}
		double distance = Math.Max(0.0, sideMargin + (containerWidth - cardWidth) / 2.0 - EdgeGap);
		return position == "Left" ? -distance : distance;
	}
}
