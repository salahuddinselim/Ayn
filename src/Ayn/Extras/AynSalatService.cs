using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WindowsBuddy.Extras;

/// <summary>One prayer on one day. <see cref="Name"/> is the stable key; show <see cref="DisplayName"/> to the user.</summary>
public sealed record AynPrayerTime(string Name, DateTime Time)
{
    /// <summary>The name for the screen: Dhuhr reads "Jumu'ah" on a Friday.</summary>
    public string DisplayName => AynSalatService.DisplayName(Name, Time);
}

public sealed class AynSalatService
{
    /// <summary>Calculation methods shown in the settings dropdown: stored key and display label.</summary>
    public static readonly (string Key, string Label)[] MethodOptions =
    {
        ("KarachiHanafi", "Karachi (Hanafi)"),
        ("Karachi", "Karachi (Shafi'i)"),
        ("MWL", "Muslim World League"),
        ("ISNA", "ISNA (North America)"),
        ("Umm al-Qura", "Umm al-Qura"),
        ("Egyptian", "Egyptian")
    };

    public const string DefaultMethod = "KarachiHanafi";

    private static readonly Dictionary<string, (double Fajr, double Isha)> Methods = new()
    {
        ["KarachiHanafi"] = (18, 18),
        ["Karachi"] = (18, 17),
        ["ISNA"] = (15, 15),
        ["Egyptian"] = (19.5, 17.5),
        ["Umm al-Qura"] = (18.5, -1),
        ["MWL"] = (18, 17)
    };

    /// <summary>"Fajr tomorrow in 7h 15m", counted from <paramref name="now"/> to tomorrow's Fajr.</summary>
    public static string FajrTomorrowText(DateTime now, DateTime tomorrowFajr)
    {
        TimeSpan left = tomorrowFajr - now;
        if (left < TimeSpan.Zero) left = TimeSpan.Zero;
        return "Fajr tomorrow in " + (int)left.TotalHours + "h " + left.Minutes + "m";
    }

    public const string JumuahName = "Jumu'ah";

    /// <summary>True for the Friday Dhuhr, which is prayed as Jumu'ah.</summary>
    public static bool IsJumuah(string name, DateTime date) =>
        date.DayOfWeek == DayOfWeek.Friday && string.Equals(name, "Dhuhr", StringComparison.OrdinalIgnoreCase);

    /// <summary>The prayer's name for the screen on a given date. Logs and reminder keys keep the plain name.</summary>
    public static string DisplayName(string name, DateTime date) => IsJumuah(name, date) ? JumuahName : name;

    /// <summary>
    /// Moves the Friday Dhuhr to the mosque's Jumu'ah time ("HH:mm"). Blank, unreadable, or outside the
    /// Dhuhr window (before it begins, or once Asr has begun) keeps the calculated time.
    /// </summary>
    public static IReadOnlyList<AynPrayerTime> WithJumuahTime(IReadOnlyList<AynPrayerTime> prayers, string jumuahTime)
    {
        var dhuhr = prayers.FirstOrDefault(p => IsJumuah(p.Name, p.Time));
        var asr = prayers.FirstOrDefault(p => p.Name == "Asr");
        if (dhuhr == null || asr == null || !TryParseTime(jumuahTime, out var time)) return prayers;
        var at = dhuhr.Time.Date + time.ToTimeSpan();
        if (at < dhuhr.Time || at >= asr.Time) return prayers;
        return prayers.Select(p => p == dhuhr ? p with { Time = at } : p).ToList();
    }

    /// <summary>Reads a 24-hour time such as "13:30" or "9:05".</summary>
    public static bool TryParseTime(string text, out TimeOnly time) =>
        TimeOnly.TryParseExact((text ?? "").Trim(), "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    /// <summary>
    /// The prayers to remind about: none while prayer notifications are off, and never sunrise, which only marks
    /// the end of Fajr. Every prayer alert goes through this, so the Settings switch covers them all.
    /// </summary>
    public static IEnumerable<AynPrayerTime> PrayersToRemind(bool enabled, IEnumerable<AynPrayerTime> prayers) =>
        enabled ? prayers.Where(p => WindowsBuddy.Tools.Timer.SalatLogService.IsPrayer(p.Name)) : [];

    /// <summary>The title and message of the reminder shown when a prayer begins.</summary>
    public static (string Title, string Message) ReminderText(AynPrayerTime prayer) =>
        (prayer.DisplayName + " time", IsJumuah(prayer.Name, prayer.Time)
            ? "It is time for Jumu'ah. Head to the mosque."
            : prayer.Name + " has begun. It is a good time to pause and pray.");

    public static string MethodLabel(string key) =>
        Array.Find(MethodOptions, o => string.Equals(o.Key, key, StringComparison.OrdinalIgnoreCase)).Label ?? MethodOptions[0].Label;

    public IReadOnlyList<AynPrayerTime> GetTimes(DateOnly date, double latitude, double longitude, string method, string timeZoneId)
    {
        var tz = ResolveZone(timeZoneId);
        var cfg = Methods.TryGetValue(method, out var m) ? m : Methods[DefaultMethod];
        // Hanafi madhab uses a shadow length of 2 for Asr; the others use 1.
        var asrShadow = string.Equals(method, "KarachiHanafi", StringComparison.OrdinalIgnoreCase) ? 2.0 : 1.0;
        var julian = ToJulian(date.Year, date.Month, date.Day) - longitude / 1440.0;
        var (declination, equationOfTime) = SunPosition(julian);
        var dhuhr = 12.0 - longitude / 15.0 - equationOfTime / 60.0;
        var asr = Math.Atan(1.0 / (asrShadow + Math.Tan(Deg(Math.Abs(latitude - declination))))) * 180 / Math.PI;
        var maghrib = -0.833 - 0.04 * Math.Sqrt(Math.Max(0, 900 - latitude * latitude));

        var parts = new (string Name, double Fraction)[]
        {
            ("Fajr", Angle(-cfg.Fajr, false, latitude, declination, dhuhr)),
            ("Sunrise", Angle(-0.833, false, latitude, declination, dhuhr)),
            ("Dhuhr", dhuhr),
            ("Asr", Angle(asr, true, latitude, declination, dhuhr)),
            ("Maghrib", Angle(maghrib, true, latitude, declination, dhuhr)),
            ("Isha", cfg.Isha < 0
                ? Angle(maghrib, true, latitude, declination, dhuhr) + 1.5
                : Angle(-cfg.Isha, true, latitude, declination, dhuhr))
        };

        var result = new List<AynPrayerTime>();
        foreach (var (name, fraction) in parts)
        {
            var offset = tz.GetUtcOffset(new DateTime(date.Year, date.Month, date.Day, 12, 0, 0));
            var minutes = ((int)Math.Round(fraction * 60 + offset.TotalMinutes) % 1440 + 1440) % 1440;
            result.Add(new AynPrayerTime(name, new DateTime(date.Year, date.Month, date.Day).AddMinutes(minutes)));
        }
        return result;
    }

    public static TimeZoneInfo ResolveZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { }
        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var windows))
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(windows); } catch { }
        }
        return TimeZoneInfo.Utc;
    }

    private static double Angle(double altitude, bool afterNoon, double latitude, double declination, double dhuhr)
    {
        var rhs = (Math.Sin(Deg(altitude)) - Math.Sin(Deg(latitude)) * Math.Sin(Deg(declination)))
                  / (Math.Cos(Deg(latitude)) * Math.Cos(Deg(declination)));
        if (rhs > 1 || rhs < -1) return dhuhr;
        var hourAngle = Math.Acos(rhs) * 180 / Math.PI / 15.0;
        return afterNoon ? dhuhr + hourAngle : dhuhr - hourAngle;
    }

    private static (double, double) SunPosition(double julian)
    {
        var n = julian - 2451545.0;
        var meanLongitude = (280.46 + 0.9856474 * n) % 360;
        var anomaly = Deg((357.528 + 0.9856003 * n) % 360);
        var ecliptic = Deg(meanLongitude + 1.915 * Math.Sin(anomaly) + 0.02 * Math.Sin(2 * anomaly));
        var obliquity = Deg(23.439 - 0.0000004 * n);
        var declination = Math.Asin(Math.Sin(obliquity) * Math.Sin(ecliptic)) * 180 / Math.PI;
        var ra = Math.Atan2(Math.Sin(ecliptic) * Math.Cos(obliquity), Math.Cos(ecliptic)) * 180 / Math.PI;
        if (ra < 0) ra += 360;
        var eq = 4 * (meanLongitude - ra);
        if (eq > 20) eq -= 1440;
        if (eq < -20) eq += 1440;
        return (declination, eq);
    }

    private static double ToJulian(int y, int m, int d)
    {
        if (m <= 2) { y--; m += 12; }
        var a = y / 100;
        var b = 2 - a + a / 4;
        return Math.Floor(365.25 * (y + 4716)) + Math.Floor(30.6001 * (m + 1)) + d + b - 1524.5;
    }

    private static double Deg(double value) => value * Math.PI / 180.0;
}
