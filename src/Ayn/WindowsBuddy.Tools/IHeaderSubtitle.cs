using System;

namespace WindowsBuddy.Tools;

/// <summary>
/// Implemented by tools whose header subtitle depends on their own internal state
/// (for example the Clock | Weather segments). The host refreshes the header when
/// <see cref="HeaderSubtitleChanged"/> is raised.
/// </summary>
public interface IHeaderSubtitle
{
	string HeaderSubtitle { get; }

	event EventHandler HeaderSubtitleChanged;
}
