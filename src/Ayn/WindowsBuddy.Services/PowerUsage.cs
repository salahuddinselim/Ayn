using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace WindowsBuddy.Services;

/// <summary>Settings for the electricity estimate: average load in watts, and the unit price per kWh the user types in.</summary>
public sealed record PowerSettings(double AverageWatts, double PricePerKwh)
{
    public const double DefaultWatts = 120;
    public const double MinWatts = 10;
    public const double MaxWatts = 2000;

    public static PowerSettings Default => new(DefaultWatts, 0);

    /// <summary>Keeps watts in 10 to 2000 and the unit price at zero or more. Anything not a number falls back to the default.</summary>
    public static PowerSettings Clamped(double watts, double price)
    {
        if (double.IsNaN(watts) || double.IsInfinity(watts)) watts = DefaultWatts;
        if (double.IsNaN(price) || double.IsInfinity(price)) price = 0;
        return new PowerSettings(Math.Min(MaxWatts, Math.Max(MinWatts, watts)), Math.Max(0, price));
    }
}

/// <summary>Usage for the card: today, the earlier days of this month, the month total, and the cost on that total.</summary>
public sealed record PowerUsageReport(double TodayKwh, double PreviousKwh, double MonthKwh, double Cost, bool HasPrice);

/// <summary>
/// Energy and cost estimate from time spent on AC power. Energy is watts x hours / 1000 (kWh). The estimate counts only
/// while the PC is on AC power, which includes a charging laptop.
/// </summary>
public static class PowerMath
{
    public static double Kwh(double watts, TimeSpan onAc) => watts * onAc.TotalHours / 1000.0;

    public static double Cost(double kwh, double pricePerKwh) => kwh * pricePerKwh;
}

/// <summary>
/// Tracks AC time per day and for this session, saved to %LOCALAPPDATA%\SabrWare\Ayn\power-usage.json. Days older than
/// 90 are dropped. The clock is injected so tests can move through midnight.
/// </summary>
public sealed class PowerUsageStore
{
    private const int KeepDays = 90;

    /// <summary>The app's store, kept in %LOCALAPPDATA%\SabrWare\Ayn\power-usage.json.</summary>
    public static readonly PowerUsageStore Instance = new(
        System.IO.Path.Combine(AppPaths.DataDir, "power-usage.json"), () => DateTime.Now);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _path;
    private readonly Func<DateTime> _now;
    private readonly object _gate = new();
    private UsageFile _data;
    private TimeSpan _session;

    public PowerUsageStore(string path, Func<DateTime> now)
    {
        _path = path ?? throw new ArgumentNullException(nameof(path));
        _now = now ?? throw new ArgumentNullException(nameof(now));
    }

    public PowerSettings Settings
    {
        get { lock (_gate) return Data.Settings; }
        set
        {
            lock (_gate)
            {
                Data.Settings = PowerSettings.Clamped(value.AverageWatts, value.PricePerKwh);
                Save();
            }
        }
    }

    /// <summary>AC time for the current session (since this store was created).</summary>
    public TimeSpan Session { get { lock (_gate) return _session; } }

    /// <summary>AC time recorded for one day.</summary>
    public TimeSpan OnAcOn(DateTime day)
    {
        lock (_gate)
        {
            return Data.Days.TryGetValue(Key(day), out var seconds) ? TimeSpan.FromSeconds(seconds) : TimeSpan.Zero;
        }
    }

    /// <summary>Adds time spent on AC power. Ignored when the PC is on battery, or the span is not positive.</summary>
    public void AddAcTime(TimeSpan span, bool onAcPower)
    {
        if (!onAcPower || span <= TimeSpan.Zero) return;
        lock (_gate)
        {
            _session += span;
            var key = Key(_now());
            Data.Days[key] = (Data.Days.TryGetValue(key, out var seconds) ? seconds : 0) + span.TotalSeconds;
            Prune(_now().Date);
            Save();
        }
    }

    /// <summary>
    /// Usage for the card at <paramref name="now"/>: today's kWh, the kWh of the earlier days in the same month, and the
    /// month total. The cost is the month total times the unit price, and is only priced when a unit price is set.
    /// </summary>
    public PowerUsageReport Report(DateTime now)
    {
        var settings = Settings;
        lock (_gate)
        {
            string todayKey = Key(now);
            string monthPrefix = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            double todaySeconds = Data.Days.TryGetValue(todayKey, out var t) ? t : 0;
            double previousSeconds = 0;
            foreach (var pair in Data.Days)
            {
                if (pair.Key.StartsWith(monthPrefix, StringComparison.Ordinal) && string.CompareOrdinal(pair.Key, todayKey) < 0)
                {
                    previousSeconds += pair.Value;
                }
            }
            double today = PowerMath.Kwh(settings.AverageWatts, TimeSpan.FromSeconds(todaySeconds));
            double previous = PowerMath.Kwh(settings.AverageWatts, TimeSpan.FromSeconds(previousSeconds));
            double month = today + previous;
            bool priced = settings.PricePerKwh > 0;
            return new PowerUsageReport(today, previous, month, priced ? PowerMath.Cost(month, settings.PricePerKwh) : 0, priced);
        }
    }

    /// <summary>kWh for a span of AC time, and its cost at the unit price.</summary>
    public (double Kwh, double Cost) Estimate(TimeSpan onAc)
    {
        var settings = Settings;
        var kwh = PowerMath.Kwh(settings.AverageWatts, onAc);
        return (kwh, PowerMath.Cost(kwh, settings.PricePerKwh));
    }

    private void Prune(DateTime today)
    {
        var cutoff = today.AddDays(-KeepDays);
        foreach (var key in new List<string>(Data.Days.Keys))
        {
            if (DateTime.TryParse(key, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) && day < cutoff)
            {
                Data.Days.Remove(key);
            }
        }
    }

    private static string Key(DateTime day) => day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private UsageFile Data
    {
        get
        {
            if (_data != null) return _data;
            try
            {
                if (File.Exists(_path)) _data = JsonSerializer.Deserialize<UsageFile>(File.ReadAllText(_path), Json);
            }
            catch
            {
                // A damaged file starts fresh. Usage is an estimate, so losing it is acceptable.
            }
            _data ??= new UsageFile();
            _data.Days ??= new Dictionary<string, double>();
            _data.Settings ??= PowerSettings.Default;
            _data.Settings = PowerSettings.Clamped(_data.Settings.AverageWatts, _data.Settings.PricePerKwh);
            return _data;
        }
    }

    private void Save()
    {
        try
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(_path, JsonSerializer.Serialize(Data, Json));
        }
        catch
        {
            // Saving is best effort.
        }
    }

    private sealed class UsageFile
    {
        public PowerSettings Settings { get; set; } = PowerSettings.Default;
        public Dictionary<string, double> Days { get; set; } = new();
    }
}
