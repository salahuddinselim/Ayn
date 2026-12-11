namespace Ayn.Routine;

/// <summary>
/// Pure, UI-free routine watchdog. The WPF host feeds it one sample every 5 s and
/// renders the returned alerts as sticky or transient notch cards. Keeping the
/// state machine independent of WPF makes it fully unit-testable.
/// </summary>
public sealed class RoutineWatchdogService
{
    private readonly RoutineWatchdogConfig _config;
    private readonly HashSet<string> _firedToday = new(StringComparer.Ordinal);
    private string _date = "";

    private DateTime _last;
    private bool _hasLast;
    private TimeSpan _youtube;
    private TimeSpan _youtubeAway;
    private TimeSpan _sitting;
    private TimeSpan _idle;
    private TimeSpan _waterActive;
    private bool _youtubeWarned;
    private bool _youtubeBreakPrompted;
    private DateTime? _youtubePersistentAt;
    private bool _snoozeUsed;
    private DateTime? _snoozedUntil;
    private bool _snoozeResetPending;
    private bool _standUpDue;
    private DateTime? _standUpEnd;
    private string? _stickyKey;
    private DateTime? _stickyUntil;
    private int _stickyPriority;
    private int _waterGlasses;
    private bool _fasting;

    public RoutineWatchdogService(RoutineWatchdogConfig? config = null)
    {
        _config = config ?? new RoutineWatchdogConfig();
        _fasting = _config.FastingMode;
    }

    public RoutineWatchdogSnapshot Snapshot => new(
        _youtube,
        _youtubeAway,
        _sitting,
        _idle,
        _waterGlasses,
        _fasting,
        _standUpDue,
        _standUpDue && _standUpEnd.HasValue ? _standUpEnd.Value - _last : null,
        _snoozedUntil.HasValue && _last < _snoozedUntil.Value,
        _snoozeUsed ? 1 : 0,
        _stickyKey);

    public void SetFasting(bool value) => _fasting = value;

    public void AddWaterGlass() => _waterGlasses++;

    public void SnoozeStandUp()
    {
        if (!_standUpDue && !_snoozeUsed) return;
        _standUpDue = false;
        _standUpEnd = null;
        _snoozeUsed = true;
        _snoozedUntil = _last.AddMinutes(_config.BreakLengthMinutes);
        _snoozeResetPending = true;
        _sitting = TimeSpan.Zero;
        if (_stickyKey?.Equals("standup", StringComparison.OrdinalIgnoreCase) == true) _stickyKey = null;
    }

    public void Acknowledge(string key)
    {
        if (string.Equals(_stickyKey, key, StringComparison.OrdinalIgnoreCase))
        {
            _stickyKey = null;
            _stickyUntil = null;
        }
    }

    public IReadOnlyList<RoutineAlert> Tick(WatchdogInputs inputs)
    {
        var now = inputs.Now;
        var date = Key.Date(now);
        if (date != _date)
        {
            _date = date;
            _firedToday.Clear();
        }

        if (!_hasLast)
        {
            _hasLast = true;
            _last = now;
            return Array.Empty<RoutineAlert>();
        }

        var delta = now - _last;
        // Clock jump, sleep/resume, or debugger pause: do not inflate counters.
        if (delta <= TimeSpan.Zero || delta > TimeSpan.FromMinutes(30))
        {
            _last = now;
            return Array.Empty<RoutineAlert>();
        }
        _last = now;

        var alerts = new List<RoutineAlert>();
        UpdateYouTube(delta, inputs.YouTubeActive, now, alerts);
        UpdateSitting(delta, inputs.UserActive, inputs.OnManualBreak, now, alerts);
        UpdateWater(delta, inputs.UserActive, now, alerts);
        UpdatePrayers(delta, now, inputs.Prayers, alerts);
        UpdateSchedules(delta, now, inputs.Prayers, inputs.Schedules, alerts);

        return Dispatch(now, alerts);
    }

    private void UpdateYouTube(TimeSpan delta, bool active, DateTime now, List<RoutineAlert> alerts)
    {
        if (active)
        {
            _youtube += delta;
            _youtubeAway = TimeSpan.Zero;
        }
        else
        {
            _youtubeAway += delta;
            if (_youtubeAway >= TimeSpan.FromMinutes(_config.YouTubeAwayResetMinutes))
            {
                _youtube = TimeSpan.Zero;
                _youtubeAway = TimeSpan.Zero;
                _youtubeWarned = false;
                _youtubeBreakPrompted = false;
                _youtubePersistentAt = null;
                return;
            }
        }

        var minutes = _youtube.TotalMinutes;
        if (!_youtubeWarned && minutes >= _config.YouTubeWarnMinutes)
        {
            _youtubeWarned = true;
            alerts.Add(new RoutineAlert(RoutineAlertKind.YouTubeWarning, "youtube-warn",
                "Long YouTube session", $"You have watched YouTube for {_config.YouTubeWarnMinutes} minutes.",
                RoutinePriority.YouTube));
        }
        if (!_youtubeBreakPrompted && minutes >= _config.YouTubeBreakPromptMinutes)
        {
            _youtubeBreakPrompted = true;
            alerts.Add(new RoutineAlert(RoutineAlertKind.YouTubeBreakPrompt, "youtube-break",
                "Take a 10 minute break", "Stretch, look away from the screen, then continue.",
                RoutinePriority.Break, Dismissible: true));
        }
        if (minutes >= _config.YouTubePersistentMinutes)
        {
            if (!_youtubePersistentAt.HasValue)
            {
                _youtubePersistentAt = now;
                alerts.Add(new RoutineAlert(RoutineAlertKind.YouTubePersistent, "youtube-persistent",
                    "YouTube still running", "Consider stopping for a while.", RoutinePriority.YouTube));
            }
            else if (now - _youtubePersistentAt.Value >= TimeSpan.FromMinutes(_config.YouTubeRepeatMinutes))
            {
                _youtubePersistentAt = now;
                alerts.Add(new RoutineAlert(RoutineAlertKind.YouTubePersistent, "youtube-persistent",
                    "YouTube still running", "A break is long overdue.", RoutinePriority.YouTube));
            }
        }
    }

    private void UpdateSitting(TimeSpan delta, bool userActive, bool onManualBreak, DateTime now, List<RoutineAlert> alerts)
    {
        // A break the user started from the Stretch & Break card counts as the stretch. Keep the sitting timer
        // at zero while it runs, so the stand-up alert cannot fire mid-break and the count starts fresh afterwards.
        if (onManualBreak)
        {
            CreditBreak();
            return;
        }

        if (_snoozedUntil.HasValue && _snoozeResetPending && now >= _snoozedUntil.Value)
        {
            _sitting = TimeSpan.Zero;
            _snoozeResetPending = false;
            _snoozedUntil = null;
        }

        if (userActive)
        {
            _sitting += delta;
            _idle = TimeSpan.Zero;
        }
        else
        {
            _idle += delta;
            if (_idle >= TimeSpan.FromMinutes(_config.BreakCreditMinutes))
            {
                CreditBreak();
                return;
            }
        }

        var snoozed = _snoozedUntil.HasValue && now < _snoozedUntil.Value;
        if (!_standUpDue && !snoozed && _sitting >= TimeSpan.FromMinutes(_config.SittingGoalMinutes))
        {
            _standUpDue = true;
            _standUpEnd = now.AddMinutes(_config.BreakLengthMinutes);
            alerts.Add(new RoutineAlert(RoutineAlertKind.StandUp, "standup",
                "Stand & stretch", "You have been sitting for a while. Move for 10 minutes.",
                RoutinePriority.StandUp, Sticky: true,
                Countdown: TimeSpan.FromMinutes(_config.BreakLengthMinutes), Dismissible: false));
        }
        else if (_standUpDue && _standUpEnd.HasValue)
        {
            var remaining = _standUpEnd.Value - now;
            if (remaining > TimeSpan.Zero)
            {
                alerts.Add(new RoutineAlert(RoutineAlertKind.StandUpCountdown, "standup",
                    "Stand & stretch", "Break in progress.", RoutinePriority.StandUp,
                    Sticky: true, Countdown: remaining, Dismissible: false));
            }
            else
            {
                CreditBreak();
            }
        }
    }

    private void CreditBreak()
    {
        _sitting = TimeSpan.Zero;
        _idle = TimeSpan.Zero;
        _standUpDue = false;
        _standUpEnd = null;
        _snoozeUsed = false;
        _snoozedUntil = null;
        _snoozeResetPending = false;
        if (_stickyKey?.Equals("standup", StringComparison.OrdinalIgnoreCase) == true) _stickyKey = null;
    }

    private void UpdateWater(TimeSpan delta, bool userActive, DateTime now, List<RoutineAlert> alerts)
    {
        if (!userActive || _fasting) return;
        _waterActive += delta;
        if (_waterActive < TimeSpan.FromMinutes(_config.WaterIntervalMinutes)) return;
        _waterActive = TimeSpan.Zero;
        alerts.Add(new RoutineAlert(RoutineAlertKind.Water, "water",
            "Drink some water", "+1 glass (250 ml).", RoutinePriority.Water));
    }

    private void UpdatePrayers(TimeSpan delta, DateTime now, IReadOnlyList<PrayerMoment>? prayers,
        List<RoutineAlert> alerts)
    {
        if (prayers is null) return;
        foreach (var prayer in prayers)
        {
            var headsUpMinutes = prayer.IsJumuah ? _config.JumuahHeadsUpMinutes : _config.PrayerHeadsUpMinutes;
            var head = prayer.Time.AddMinutes(-headsUpMinutes);
            if (now >= head && now < head + delta && Once($"salat-headup-{prayer.Name}"))
                alerts.Add(new RoutineAlert(RoutineAlertKind.PrayerHeadsUp,
                    $"salat-headup-{prayer.Name}", $"{prayer.DisplayName} in {headsUpMinutes} minutes",
                    prayer.IsJumuah ? "Get ready and head to the mosque." : "Wrap up what you are doing.", RoutinePriority.Salat));

            if (now >= prayer.Time && now < prayer.Time + delta && Once($"salat-{prayer.Name}"))
                alerts.Add(new RoutineAlert(RoutineAlertKind.PrayerAzan, $"salat-{prayer.Name}",
                    $"{prayer.DisplayName} — Azan",
                    prayer.IsJumuah ? "It is time for Jumu'ah. Head to the mosque." : "It is time to pray.", RoutinePriority.Salat,
                    Sticky: true, Dismissible: false));
        }
    }

    private void UpdateSchedules(TimeSpan delta, DateTime now, IReadOnlyList<PrayerMoment>? prayers,
        IReadOnlyList<RoutineSchedule>? schedules, List<RoutineAlert> alerts)
    {
        if (schedules is null) return;
        foreach (var schedule in schedules)
        {
            var at = Resolve(schedule, prayers, now);
            if (!at.HasValue) continue;

            if (schedule.PrepMinutes > 0)
            {
                var prep = at.Value.AddMinutes(-schedule.PrepMinutes);
                if (now >= prep && now < prep + delta && Once($"{schedule.Key}-prep"))
                    alerts.Add(new RoutineAlert(RoutineAlertKind.GymPrep, $"{schedule.Key}-prep",
                        $"{schedule.Title} soon", $"Get ready — {schedule.Title} starts in {schedule.PrepMinutes} minutes.",
                        RoutinePriority.Meal));
            }

            if (now >= at.Value && now < at.Value + delta && Once(schedule.Key))
            {
                var gym = schedule.Key.Equals("gym", StringComparison.OrdinalIgnoreCase);
                alerts.Add(new RoutineAlert(gym ? RoutineAlertKind.GymGo : RoutineAlertKind.Food,
                    schedule.Key, schedule.Title,
                    gym ? "Time to move — a short walk is enough." : "Time to eat. Step away from the screen.",
                    RoutinePriority.Meal, WalkingAnimation: gym));
            }
        }
    }

    private static DateTime? Resolve(RoutineSchedule schedule, IReadOnlyList<PrayerMoment>? prayers, DateTime now)
    {
        if (schedule.FixedTime.HasValue)
            return now.Date.Add(schedule.FixedTime.Value.ToTimeSpan());
        if (prayers is null || string.IsNullOrEmpty(schedule.AnchorPrayer)) return null;
        var anchor = prayers.FirstOrDefault(p =>
            p.Name.Equals(schedule.AnchorPrayer, StringComparison.OrdinalIgnoreCase));
        return anchor?.Time.AddMinutes(schedule.OffsetMinutes);
    }

    private bool Once(string key)
    {
        if (!_firedToday.Add(key)) return false;
        return true;
    }

    private IReadOnlyList<RoutineAlert> Dispatch(DateTime now, List<RoutineAlert> alerts)
    {
        if (alerts.Count == 0) return alerts;

        var sticky = alerts.Where(a => a.Sticky).OrderByDescending(a => a.Priority).FirstOrDefault();
        if (sticky is not null)
        {
            _stickyKey = sticky.Key;
            _stickyUntil = now.AddMinutes(10);
            _stickyPriority = sticky.Priority;
            return alerts.Where(a => a.Sticky || a.Priority >= sticky.Priority).ToArray();
        }

        if (_stickyUntil.HasValue && now < _stickyUntil.Value)
            return alerts.Where(a => a.Priority >= _stickyPriority).ToArray();

        _stickyKey = null;
        return alerts;
    }
}
