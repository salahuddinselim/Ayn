using System;
using System.Windows;
using System.Windows.Media;

namespace WindowsBuddy.BuddyCapsule.Core;

/// <summary>
/// Generic status hook for features that want a short attention pulse on the notch edge light.
/// Callers do not need to know anything about the notch surface: prayer alerts, timer
/// completions and the clock's focus timer all go through <see cref="Pulse"/>.
/// Callers may run on background threads; the pulse is always executed on the UI thread.
/// </summary>
public static class NotchStatus
{
	public static void Pulse(Color color)
	{
		var app = Application.Current;
		if (app == null)
		{
			return;
		}
		if (!app.Dispatcher.CheckAccess())
		{
			app.Dispatcher.BeginInvoke(new Action(() => Pulse(color)));
			return;
		}
		CapsuleWindow.Instance?.PulseEdgeLight(color);
	}
}
