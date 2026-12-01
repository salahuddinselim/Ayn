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
    private readonly System.Threading.Timer _reminderTimer;
    private readonly AynSalatService _salat = new();
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private TimeSpan _activeWork;
    private int _tickCount;
    private TimeSpan _activeBreak;
    private bool _onBreak;
    private readonly HashSet<string> _firedToday = [];
    private DateOnly _firedDate = DateOnly.FromDateTime(DateTime.Today);
    private DateOnly _prayerDate;
    private string _prayerKey = "";
    private IReadOnlyList<AynPrayerTime> _prayers = [];

    public static AynExtrasService Instance { get; } = new();

    public AynExtrasConfig Config { get; private set; } = AynExtrasConfig.Load();

    public TimeSpan ActiveWork => _activeWork;
    public TimeSpan ActiveBreak => _activeBreak;
    public bool OnBreak => _onBreak;

    private AynExtrasService()
    {
        _reminderTimer = new System.Threading.Timer(Tick, null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(15));
    }

    public void Start() { }

    public void Save() => Config.Save();

    private void Tick(object? _)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (_firedDate != today) { _firedDate = today; _firedToday.Clear(); }
        // Idle time only pauses the work and break counting. Prayer and meal alerts are time-based, so they always fire.
        bool idle = IsIdle();
        if (++_tickCount % 4 == 0)
        {
            TransactionLogger.Info($"[Break] idle={idle} workSec={_activeWork.TotalSeconds:0} onBreak={_onBreak} enabled={Config.BreakEnabled} limit={Config.WorkMinutes}m");
        }

        if (Config.BreakEnabled && !idle)
        {
            if (_onBreak)
            {
                _activeBreak += TimeSpan.FromSeconds(15);
                if (_activeBreak >= TimeSpan.FromMinutes(Config.BreakMinutes))
                {
                    _onBreak = false;
                    _activeBreak = TimeSpan.Zero;
                    _activeWork = TimeSpan.Zero;
                    AynNudgeService.Instance.Show("break-over", "Break over", "Welcome back - ready to focus again?", AynNudgePriority.Break);
                }
            }
            else
            {
                _activeWork += TimeSpan.FromSeconds(15);
                if (_activeWork >= TimeSpan.FromMinutes(Math.Max(1, Config.WorkMinutes)))
                {
                    _onBreak = true;
                    _activeBreak = TimeSpan.Zero;
                    AynNudgeService.Instance.Show("break", "Walk break",
                        $"You have been at the screen for {Config.WorkMinutes} minute{(Config.WorkMinutes == 1 ? "" : "s")}. Stand up and walk for {Config.BreakMinutes} minute{(Config.BreakMinutes == 1 ? "" : "s")}.",
                        AynNudgePriority.Break);
                }
            }
        }

        if (Config.MealEnabled)
        {
            FireOnce("lunch", Config.LunchTime, "Lunch time", "You are still at the computer. Take a moment to eat.");
            FireOnce("dinner", Config.DinnerTime, "Dinner time", "You are still at the computer. Take a moment to eat.");
        }

        if (Config.SalatEnabled)
        {
            foreach (var prayer in GetPrayers(today))
            {
                if (DateTime.Now >= prayer.Time && DateTime.Now < prayer.Time.AddMinutes(30))
                    FireOnce("salat-" + prayer.Name, prayer.Time.ToString("HH:mm"),
                        prayer.Name + " time", $"{prayer.Name} has begun. It is a good time to pause and pray.");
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
        AynNudgeService.Instance.Show(key, title, message, AynNudgePriority.Salat);
        if (key.StartsWith("salat-", StringComparison.Ordinal))
            NotchStatus.Pulse(ThemeTokens.Target(ThemeTokens.Warning));
    }

    public void StartBreak()
    {
        _onBreak = true;
        _activeBreak = TimeSpan.Zero;
    }

    public void SkipBreak()
    {
        _onBreak = false;
        _activeBreak = TimeSpan.Zero;
        _activeWork = TimeSpan.Zero;
    }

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

    /// <summary>Tomorrow's prayer times, for the countdown after today's last prayer has passed.</summary>
    public IReadOnlyList<AynPrayerTime> TomorrowPrayers() => GetPrayers(DateOnly.FromDateTime(DateTime.Today).AddDays(1));

    private IReadOnlyList<AynPrayerTime> GetPrayers(DateOnly date)
    {
        var key = SharedLocation.Latitude.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                  Config.Longitude.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                  Config.SalatMethod + "|" + Config.TimezoneId;
        if (_prayerDate == date && _prayerKey == key) return _prayers;
        _prayerDate = date;
        _prayerKey = key;
        _prayers = _salat.GetTimes(date, SharedLocation.Latitude, SharedLocation.Longitude, Config.SalatMethod, Config.TimezoneId);
        return _prayers;
    }

    public void Dispose()
    {
        _reminderTimer.Dispose();
        _http.Dispose();
    }
}
