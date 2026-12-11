using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using WindowsBuddy.Core;
using WindowsBuddy.Services;

namespace WindowsBuddy.Tools.Timer;

public enum PrayerStatus
{
    Pending,
    Completed,
    Missed,
}

/// <summary>A prayer that was marked Missed, with the date it belongs to.</summary>
public sealed record MissedPrayer(DateTime Date, string Prayer);

/// <summary>
/// The five daily prayers, marked per day. Days can be filled in later, so a prayer missed while the PC was off
/// or at university can still be marked. Saved to %LOCALAPPDATA%\SabrWare\Ayn\salat-log.json.
/// Streak rule: today does not break a streak while it is still in progress. Counting starts at today if
/// today is complete, otherwise at yesterday.
/// </summary>
public sealed class SalatLogService
{
    public static readonly string[] Prayers = { "Fajr", "Dhuhr", "Asr", "Maghrib", "Isha" };

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _path;
    private readonly Func<DateTime> _now;
    private readonly object _gate = new();
    private LogFile _data;

    public static readonly SalatLogService Instance = new(
        Path.Combine(AppPaths.DataDir, "salat-log.json"), () => DateTime.Now);

    public SalatLogService(string path, Func<DateTime> now)
    {
        _path = path ?? throw new ArgumentNullException(nameof(path));
        _now = now ?? throw new ArgumentNullException(nameof(now));
    }

    public DateTime Today => _now().Date;

    /// <summary>Sets one prayer's status for a date. Unknown prayer names are ignored.</summary>
    public void SetStatus(DateTime date, string prayer, PrayerStatus status)
    {
        if (!IsPrayer(prayer)) return;
        lock (_gate)
        {
            var key = Key(date);
            if (!Data.Days.TryGetValue(key, out var day))
            {
                day = new Dictionary<string, PrayerStatus>(StringComparer.OrdinalIgnoreCase);
                Data.Days[key] = day;
            }
            if (status == PrayerStatus.Pending) day.Remove(prayer);
            else day[prayer] = status;
            Save();
        }
    }

    public PrayerStatus GetStatus(DateTime date, string prayer)
    {
        lock (_gate)
        {
            return Data.Days.TryGetValue(Key(date), out var day) && day.TryGetValue(prayer, out var s) ? s : PrayerStatus.Pending;
        }
    }

    /// <summary>How many of the five prayers are Completed on a date (0 to 5).</summary>
    public int CompletedCount(DateTime date) => Prayers.Count(p => GetStatus(date, p) == PrayerStatus.Completed);

    /// <summary>True when all five prayers are Completed on a date.</summary>
    public bool IsDayComplete(DateTime date) => CompletedCount(date) == Prayers.Length;

    /// <summary>Consecutive all-five days ending at today, or at yesterday when today is not complete yet.</summary>
    public int CurrentStreak()
    {
        var day = IsDayComplete(Today) ? Today : Today.AddDays(-1);
        int streak = 0;
        while (IsDayComplete(day))
        {
            streak++;
            day = day.AddDays(-1);
        }
        return streak;
    }

    /// <summary>Every day on record where all five prayers were Completed.</summary>
    public int TotalCompletedDays()
    {
        lock (_gate)
        {
            return Data.Days.Keys
                .Select(k => DateTime.ParseExact(k, "yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Count(IsDayComplete);
        }
    }

    /// <summary>Prayers marked Missed in the last <paramref name="days"/> days, newest first, in prayer order within a day.</summary>
    public IReadOnlyList<MissedPrayer> RecentMissed(int days = 30)
    {
        var result = new List<MissedPrayer>();
        var from = Today.AddDays(-Math.Max(1, days));
        for (var d = Today; d >= from; d = d.AddDays(-1))
        {
            foreach (var p in Prayers)
            {
                if (GetStatus(d, p) == PrayerStatus.Missed) result.Add(new MissedPrayer(d, p));
            }
        }
        return result;
    }

    /// <summary>One line per missed prayer, e.g. "Dec 1: Asr missed".</summary>
    public IReadOnlyList<string> MissedLines(int days = 30) =>
        RecentMissed(days).Select(m => m.Date.ToString("MMM d", CultureInfo.InvariantCulture) + ": " + WindowsBuddy.Extras.AynSalatService.DisplayName(m.Prayer, m.Date) + " missed").ToList();

    public static bool IsPrayer(string name) => Prayers.Any(p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase));

    private static string Key(DateTime date) => date.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private LogFile Data
    {
        get
        {
            if (_data != null) return _data;
            try
            {
                if (File.Exists(_path))
                {
                    var raw = JsonSerializer.Deserialize<LogFileDto>(File.ReadAllText(_path), Json);
                    _data = Convert(raw);
                }
            }
            catch (Exception ex)
            {
                TransactionLogger.Warn("Salat log unreadable, starting fresh: " + ex.Message);
                HydrationService.QuarantineUnreadable(_path);
            }
            _data ??= new LogFile();
            return _data;
        }
    }

    private void Save()
    {
        try
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var dto = new LogFileDto
            {
                Days = Data.Days.ToDictionary(
                    kv => kv.Key,
                    kv => kv.Value.ToDictionary(p => p.Key, p => p.Value.ToString()))
            };
            File.WriteAllText(_path, JsonSerializer.Serialize(dto, Json));
        }
        catch (Exception ex)
        {
            TransactionLogger.Warn("Salat log save failed: " + ex.Message);
        }
    }

    private static LogFile Convert(LogFileDto dto)
    {
        var file = new LogFile();
        if (dto?.Days == null) return file;
        foreach (var day in dto.Days)
        {
            var map = new Dictionary<string, PrayerStatus>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in day.Value ?? new Dictionary<string, string>())
            {
                if (IsPrayer(p.Key) && Enum.TryParse<PrayerStatus>(p.Value, out var status) && status != PrayerStatus.Pending)
                {
                    map[p.Key] = status;
                }
            }
            file.Days[day.Key] = map;
        }
        return file;
    }

    private sealed class LogFile
    {
        public Dictionary<string, Dictionary<string, PrayerStatus>> Days { get; } = new();
    }

    private sealed class LogFileDto
    {
        public Dictionary<string, Dictionary<string, string>> Days { get; set; } = new();
    }
}
