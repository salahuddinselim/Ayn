using System;
using System.Collections.Generic;
using System.Threading;

namespace WindowsBuddy.Services;

/// <summary>
/// Keeps today's and the last seven days' PC screen-on time up to date, once a minute.
/// Runs only while the user's "System screen time" permission is on. Reads the event log on a
/// background thread; the UI reads the cached values.
/// </summary>
public sealed class PcUptimeService
{
    public static readonly PcUptimeService Instance = new();

    private readonly object _gate = new();
    private Timer _timer;
    private DayScreenTime _today;
    private IReadOnlyList<DayScreenTime> _week = Array.Empty<DayScreenTime>();

    public event Action Changed;

    /// <summary>Today's totals, or null when the permission is off or nothing has been read yet.</summary>
    public DayScreenTime Today
    {
        get { lock (_gate) return _today; }
    }

    public IReadOnlyList<DayScreenTime> Week
    {
        get { lock (_gate) return _week; }
    }

    public void Start()
    {
        if (_timer != null) return;
        _timer = new Timer(_ => Refresh(), null, TimeSpan.Zero, TimeSpan.FromMinutes(1));
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
        lock (_gate)
        {
            _today = null;
            _week = Array.Empty<DayScreenTime>();
        }
        Changed?.Invoke();
    }

    /// <summary>Reads the event log and recalculates. Does nothing unless the permission is on.</summary>
    public void Refresh()
    {
        if (!PermissionStore.Current.SystemScreenTime) return;
        try
        {
            var now = DateTime.Now;
            var events = PcEventLog.ReadSince(now.Date.AddDays(-7));
            var today = DateOnly.FromDateTime(now);
            lock (_gate)
            {
                _today = PcUptime.ForDay(events, today, now);
                _week = PcUptime.Week(events, today, now);
            }
            Changed?.Invoke();
        }
        catch
        {
            // Leave the last good values in place if the log cannot be read.
        }
    }
}
