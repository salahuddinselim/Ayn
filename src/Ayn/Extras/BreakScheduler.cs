using System;

namespace WindowsBuddy.Extras;

public enum BreakEvent
{
    None,

    /// <summary>The work session is over. A reminder is pending until it is dismissed or expires.</summary>
    BreakDue,

    /// <summary>A started break finished. The next work session starts now.</summary>
    BreakComplete,
}

/// <summary>
/// The work and break cycle, as pure logic so it can be tested without timers or the UI.
/// A break reminder is raised once per work session. It stays pending for <see cref="ReminderLife"/>, then expires,
/// and either way the next work session starts from zero. A break only runs after the user starts it, for any length
/// from <see cref="MinBreakMinutes"/> to <see cref="MaxBreakMinutes"/>.
/// </summary>
public sealed class BreakScheduler
{
    public const int MinBreakMinutes = 1;
    public const int MaxBreakMinutes = 120;
    public const int DefaultBreakMinutes = 5;
    public static readonly TimeSpan ReminderLife = TimeSpan.FromSeconds(15);

    private DateTime _reminderShownAt;

    public BreakScheduler(TimeSpan workLength)
    {
        WorkLength = workLength > TimeSpan.Zero ? workLength : TimeSpan.FromMinutes(25);
    }

    /// <summary>Length of a work session before a reminder is raised.</summary>
    public TimeSpan WorkLength { get; set; }

    public TimeSpan Work { get; private set; }

    public bool ReminderPending { get; private set; }

    public bool OnBreak { get; private set; }

    public bool Paused { get; private set; }

    public TimeSpan BreakElapsed { get; private set; }

    public TimeSpan BreakLength { get; private set; }

    /// <summary>Time left in the running break, or zero when none is running.</summary>
    public TimeSpan BreakRemaining => OnBreak ? (BreakLength - BreakElapsed).Max(TimeSpan.Zero) : TimeSpan.Zero;

    /// <summary>The live readout, "MM:SS", or "" when no break is running.</summary>
    public string Countdown => OnBreak ? Format(BreakRemaining) : "";

    /// <summary>
    /// Advances the cycle by <paramref name="step"/>. Idle time does not count, as before. Returns the event that
    /// happened on this step, if any.
    /// </summary>
    public BreakEvent Tick(TimeSpan step, bool idle, DateTime now)
    {
        if (idle || step <= TimeSpan.Zero) return BreakEvent.None;

        if (OnBreak)
        {
            if (Paused) return BreakEvent.None;
            BreakElapsed += step;
            if (BreakElapsed < BreakLength) return BreakEvent.None;
            Finish();
            return BreakEvent.BreakComplete;
        }

        if (ReminderPending) return BreakEvent.None;
        Work += step;
        if (Work < WorkLength) return BreakEvent.None;
        ReminderPending = true;
        _reminderShownAt = now;
        return BreakEvent.BreakDue;
    }

    /// <summary>
    /// Clears the pending reminder once it has been on screen for <see cref="ReminderLife"/>. The work session
    /// restarts. Returns true when it cleared something.
    /// </summary>
    public bool ExpireReminder(DateTime now)
    {
        if (!ReminderPending || now < _reminderShownAt + ReminderLife) return false;
        Dismiss();
        return true;
    }

    /// <summary>The user dismissed the reminder. The next work session starts now, so it cannot re-fire at once.</summary>
    public void Dismiss()
    {
        ReminderPending = false;
        Work = TimeSpan.Zero;
    }

    /// <summary>Starts a break of the given length, clamped to 1 to 120 minutes.</summary>
    public void StartBreak(int minutes)
    {
        ReminderPending = false;
        Work = TimeSpan.Zero;
        BreakLength = TimeSpan.FromMinutes(Clamp(minutes));
        BreakElapsed = TimeSpan.Zero;
        Paused = false;
        OnBreak = true;
    }

    public void Pause()
    {
        if (OnBreak) Paused = true;
    }

    public void Resume()
    {
        if (OnBreak) Paused = false;
    }

    /// <summary>Ends the running break early. The next work session starts now.</summary>
    public void End()
    {
        if (OnBreak) Finish();
    }

    /// <summary>
    /// Skip: clears a pending reminder, or ends a running break. Either way the next work session starts now. A skipped
    /// break is not counted as completed. Returns true when something was skipped.
    /// </summary>
    public bool Skip()
    {
        if (ReminderPending)
        {
            Dismiss();
            return true;
        }
        if (OnBreak)
        {
            Finish();
            return true;
        }
        return false;
    }

    public static int Clamp(int minutes) => Math.Min(MaxBreakMinutes, Math.Max(MinBreakMinutes, minutes));

    /// <summary>Formats a span as "MM:SS" (minutes can exceed 59 for long breaks).</summary>
    public static string Format(TimeSpan span)
    {
        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
        int total = (int)Math.Ceiling(span.TotalSeconds);
        return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
    }

    private void Finish()
    {
        OnBreak = false;
        Paused = false;
        BreakElapsed = TimeSpan.Zero;
        BreakLength = TimeSpan.Zero;
        Work = TimeSpan.Zero;
    }
}

internal static class TimeSpanExtensions
{
    public static TimeSpan Max(this TimeSpan a, TimeSpan b) => a >= b ? a : b;
}
