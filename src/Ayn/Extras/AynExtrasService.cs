using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WindowsBuddy.BuddyCapsule.Core;
using WindowsBuddy.Core;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.Extras;

public sealed class AynExtrasService : IDisposable
{
    private System.Threading.Timer? _reminderTimer;
    private readonly AynSalatService _salat = new();
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private readonly BreakScheduler _breaks = new(TimeSpan.FromMinutes(25));
    private int _tickCount;
    private readonly HashSet<string> _firedToday = [];
    private DateOnly _firedDate = DateOnly.FromDateTime(DateTime.Today);
    private DateOnly _prayerDate;
    private string _prayerKey = "";
    private IReadOnlyList<AynPrayerTime> _prayers = [];

    public static AynExtrasService Instance { get; } = new();

    public AynExtrasConfig Config { get; private set; } = AynExtrasConfig.Load();

    public TimeSpan ActiveWork => _breaks.Work;
    public TimeSpan ActiveBreak => _breaks.BreakElapsed;
    public bool OnBreak => _breaks.OnBreak;

    /// <summary>The live "MM:SS" readout for a running break, or "" when none is running.</summary>
    public string BreakCountdown => _breaks.Countdown;

    /// <summary>The break scheduler, for the Stretch &amp; Break card's controls.</summary>
    public BreakScheduler Breaks => _breaks;

    private AynExtrasService()
    {
        // No timer here. The setup tour reads Config before the agreement is accepted; starting reminders then would
        // write to the profile (weather, routines) even if the user declines. Start() runs once the app really starts.
    }

    /// <summary>Starts the reminder loop (breaks, meals, Salat). Called once Ayn starts after the agreement is accepted.</summary>
    public void Start()
    {
        if (_reminderTimer != null) return;
        var timer = new System.Threading.Timer(Tick, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        if (Interlocked.CompareExchange(ref _reminderTimer, timer, null) != null)
        {
            timer.Dispose();
            return;
        }
        timer.Change(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(15));
    }

    public void Save() => Config.Save();

    private void Tick(object? _)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (_firedDate != today) { _firedDate = today; _firedToday.Clear(); }
        // Idle time only pauses the work and break counting. Prayer and meal alerts are time-based, so they always fire.
        bool idle = IsIdle();
        if (++_tickCount % 4 == 0)
        {
            TransactionLogger.Info($"[Break] idle={idle} workSec={_breaks.Work.TotalSeconds:0} onBreak={_breaks.OnBreak} enabled={Config.BreakEnabled} limit={Config.WorkMinutes}m");
        }

        if (Config.BreakEnabled)
        {
            // The scheduler owns the work and break cycle. A reminder fires once per session and expires on its own.
            _breaks.WorkLength = TimeSpan.FromMinutes(Math.Max(1, Config.WorkMinutes));
            var breakEvent = _breaks.Tick(TimeSpan.FromSeconds(15), idle, DateTime.Now);
            if (breakEvent == BreakEvent.BreakDue)
            {
                AynNudgeService.Instance.Show("break", "Walk break",
                    $"You have been at the screen for {Config.WorkMinutes} minute{(Config.WorkMinutes == 1 ? "" : "s")}. Take a {Config.BreakMinutes}-minute break when you are ready.",
                    AynNudgePriority.Break);
            }
            else if (breakEvent == BreakEvent.BreakComplete)
            {
                AynNudgeService.Instance.Show("break-over", "Break complete", "Welcome back - ready to focus again?", AynNudgePriority.Break,
                    chime: WindowsBuddy.BuddyCapsule.Activity.AlertChime.BreakComplete);
            }
            _breaks.ExpireReminder(DateTime.Now);
        }

        if (Config.MealEnabled)
        {
            FireOnce("lunch", Config.LunchTime, "Lunch time", "You are still at the computer. Take a moment to eat.");
            FireOnce("dinner", Config.DinnerTime, "Dinner time", "You are still at the computer. Take a moment to eat.");
        }

        foreach (var prayer in AynSalatService.PrayersToRemind(Config.SalatEnabled, GetPrayers(today)))
        {
            if (DateTime.Now >= prayer.Time && DateTime.Now < prayer.Time.AddMinutes(30))
            {
                var (title, message) = AynSalatService.ReminderText(prayer);
                FireOnce("salat-" + prayer.Name, prayer.Time.ToString("HH:mm"), title, message);
            }
        }
    }

    private void FireOnce(string key, string time, string title, string message)
    {
        if (_firedToday.Contains(key)) return;
        if (!TimeOnly.TryParse(time, out var target)) return;
        var now = TimeOnly.FromDateTime(DateTime.Now);
        if (now < target || now > target.AddMinutes(20)) return;
        _firedToday.Add(key);
        // Prayer keeps its own call-to-prayer chime. Lunch and dinner get the meal chime.
        var chime = key.StartsWith("salat-", StringComparison.Ordinal)
            ? null
            : (WindowsBuddy.BuddyCapsule.Activity.AlertChime?)WindowsBuddy.BuddyCapsule.Activity.AlertChime.Meal;
        AynNudgeService.Instance.Show(key, title, message, AynNudgePriority.Salat, chime: chime);
        if (key.StartsWith("salat-", StringComparison.Ordinal))
            NotchStatus.Pulse(ThemeTokens.Target(ThemeTokens.Warning));
    }

    /// <summary>Starts a break of the configured length. The countdown runs until it ends.</summary>
    public void StartBreak()
    {
        _breaks.StartBreak(Config.BreakMinutes);
        EnsureBreakPillTimer();
    }

    /// <summary>Starts a break of any length from 1 to 120 minutes.</summary>
    public void StartBreak(int minutes)
    {
        _breaks.StartBreak(minutes);
        EnsureBreakPillTimer();
    }

    private System.Windows.Threading.DispatcherTimer _breakPill;
    private bool _breakPillShown;

    /// <summary>
    /// Starts the one-second timer that keeps the resting pill's "Break MM:SS" readout live. It is created on the UI
    /// thread and runs only while a break is active or paused.
    /// </summary>
    private void EnsureBreakPillTimer()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null) return;
        dispatcher.BeginInvoke(new Action(() =>
        {
            if (_breakPill == null)
            {
                _breakPill = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                _breakPill.Tick += delegate { RenderBreakPill(); };
            }
            if (!_breakPill.IsEnabled) _breakPill.Start();
            RenderBreakPill();
        }));
    }

    /// <summary>On the UI thread: shows "Break MM:SS" or "Paused MM:SS" in the pill, or clears it once the break is over.</summary>
    private void RenderBreakPill()
    {
        if (_breaks.OnBreak)
        {
            var label = (_breaks.Paused ? "Paused " : "Break ") + _breaks.Countdown;
            WindowsBuddy.BuddyCapsule.Activity.PillActivityArbiter.Instance.PublishNudge(
                "break-countdown", WindowsBuddy.BuddyCapsule.Activity.ActivityType.BreakReminder, label,
                "Stretch and walk around", AynNudgeRouting.GlyphFor(WindowsBuddy.BuddyCapsule.Activity.ActivityType.BreakReminder),
                null, TimeSpan.FromSeconds(3));
            _breakPillShown = true;
            return;
        }
        if (!_breakPillShown) return;
        _breakPillShown = false;
        _breakPill?.Stop();
        var current = WindowsBuddy.BuddyCapsule.Activity.PillActivityArbiter.Instance.CurrentSnapshot;
        if (current?.Id != null && current.Id.StartsWith("nudge_break-countdown_", StringComparison.Ordinal))
        {
            WindowsBuddy.BuddyCapsule.Activity.PillActivityArbiter.Instance.DismissCurrentTransient();
        }
    }

    /// <summary>Ends the running break early. The next work session starts now.</summary>
    public void SkipBreak() => _breaks.Skip();

    private static bool IsIdle()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        return GetLastInputInfo(ref info) && Environment.TickCount - info.dwTime > 120_000;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    public async Task<bool> SetAreaFromCityAsync(string city)
    {
        if (string.IsNullOrWhiteSpace(city)) return false;
        try
        {
            var url = "https://geocoding-api.open-meteo.com/v1/search?count=1&name=" + Uri.EscapeDataString(city.Trim());
            var json = await _http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            var results = doc.RootElement.GetProperty("results");
            if (results.GetArrayLength() == 0) return false;
            var first = results[0];
            Config.Latitude = first.GetProperty("latitude").GetDouble();
            Config.Longitude = first.GetProperty("longitude").GetDouble();
            Config.City = city.Trim();
            if (first.TryGetProperty("country", out var country)) Config.Country = country.GetString() ?? Config.Country;
            if (first.TryGetProperty("timezone", out var zone)) Config.TimezoneId = zone.GetString() ?? Config.TimezoneId;
            Config.Save();
            SharedLocation.Push(Config.City, Config.Latitude, Config.Longitude);
            return true;
        }
        catch { return false; }
    }

    /// <summary>
    /// Resolves a place name from coordinates (BigDataCloud reverse geocode, no key needed).
    /// Used so the stored City always matches the stored latitude/longitude.
    /// </summary>
    public async Task<string> ReverseGeocodeAsync(double latitude, double longitude)
    {
        try
        {
            var url = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "https://api.bigdatacloud.net/data/reverse-geocode-client?latitude={0:F6}&longitude={1:F6}&localityLanguage=en", latitude, longitude);
            var json = await _http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string Get(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            var city = Get("city");
            if (string.IsNullOrWhiteSpace(city)) city = Get("principalSubdivision");
            var area = Get("locality");
            var country = Get("countryName");
            if (!string.IsNullOrWhiteSpace(country)) Config.Country = country;
            if (string.IsNullOrWhiteSpace(city)) return string.IsNullOrWhiteSpace(area) ? "" : area;
            return !string.IsNullOrWhiteSpace(area) && !string.Equals(area, city, StringComparison.OrdinalIgnoreCase)
                ? area + ", " + city
                : city;
        }
        catch { return ""; }
    }

    public async Task<bool> DetectAreaAsync()
    {
        try
        {
            var json = await _http.GetStringAsync("https://ipapi.co/json/");
            using var doc = JsonDocument.Parse(json);
            Config.Latitude = doc.RootElement.GetProperty("latitude").GetDouble();
            Config.Longitude = doc.RootElement.GetProperty("longitude").GetDouble();
            // City comes from reverse-geocoding the coordinates, never from the raw IP "city" field
            // (that field produced "india" for a Dhaka location).
            var place = await ReverseGeocodeAsync(SharedLocation.Latitude, SharedLocation.Longitude);
            if (!string.IsNullOrWhiteSpace(place)) Config.City = place;
            Config.Country = doc.RootElement.GetProperty("country_name").GetString() ?? Config.Country;
            Config.TimezoneId = doc.RootElement.GetProperty("timezone").GetString() ?? Config.TimezoneId;
            Config.Save();
            SharedLocation.Push(Config.City, Config.Latitude, Config.Longitude);
            return true;
        }
        catch { return false; }
    }

    public IReadOnlyList<AynPrayerTime> TodayPrayers() => GetPrayers(DateOnly.FromDateTime(DateTime.Today));

    /// <summary>The five prayer times for any date, used by the Salat tracker's date selector.</summary>
    public IReadOnlyList<AynPrayerTime> PrayersOn(DateTime date) => GetPrayers(DateOnly.FromDateTime(date));

    /// <summary>Tomorrow's prayer times, for the countdown after today's last prayer has passed.</summary>
    public IReadOnlyList<AynPrayerTime> TomorrowPrayers() => GetPrayers(DateOnly.FromDateTime(DateTime.Today).AddDays(1));

    private IReadOnlyList<AynPrayerTime> GetPrayers(DateOnly date)
    {
        var key = SharedLocation.Latitude.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                  Config.Longitude.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                  Config.SalatMethod + "|" + Config.TimezoneId + "|" + Config.JumuahTime;
        if (_prayerDate == date && _prayerKey == key) return _prayers;
        _prayerDate = date;
        _prayerKey = key;
        _prayers = AynSalatService.WithJumuahTime(
            _salat.GetTimes(date, SharedLocation.Latitude, SharedLocation.Longitude, Config.SalatMethod, Config.TimezoneId),
            Config.JumuahTime);
        return _prayers;
    }

    public void Dispose()
    {
        _reminderTimer?.Dispose();
        _http.Dispose();
    }
}
