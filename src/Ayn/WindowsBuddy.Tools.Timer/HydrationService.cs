using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using WindowsBuddy.Core;
using WindowsBuddy.Services;

namespace WindowsBuddy.Tools.Timer;

/// <summary>
/// Daily water intake in millilitres, saved to %LOCALAPPDATA%\SabrWare\Ayn\hydration.json. Each day has its own
/// total, so the count restarts at midnight. Old days are dropped after 60 days. The clock is injected so tests can
/// move through midnight.
/// </summary>
public sealed class HydrationService
{
    public const int DefaultTargetMl = 2500;
    public const int GlassMl = 250;
    private const int KeepDays = 60;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _path;
    private readonly Func<DateTime> _now;
    private readonly object _gate = new();
    private HydrationFile _data;

    public static readonly HydrationService Instance = new(
        Path.Combine(AppPaths.DataDir, "hydration.json"), () => DateTime.Now);

    /// <summary>Raised after the total or the target changes, so the Home card can redraw.</summary>
    public event EventHandler Changed;

    public HydrationService(string path, Func<DateTime> now)
    {
        _path = path ?? throw new ArgumentNullException(nameof(path));
        _now = now ?? throw new ArgumentNullException(nameof(now));
    }

    /// <summary>Daily goal in millilitres. Never below one glass.</summary>
    public int TargetMl
    {
        get { lock (_gate) return Data.TargetMl; }
        set
        {
            lock (_gate)
            {
                Data.TargetMl = Math.Max(GlassMl, value);
                Save();
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Today's total in millilitres.</summary>
    public int TodayMl => Get(_now().Date);

    /// <summary>The total for one calendar day. Days with no entries are 0.</summary>
    public int Get(DateTime date)
    {
        lock (_gate)
        {
            return Data.Days.TryGetValue(Key(date), out var ml) ? ml : 0;
        }
    }

    /// <summary>Adds intake to today. Returns the new total.</summary>
    public int Add(int ml)
    {
        if (ml <= 0) return TodayMl;
        return Change(ml);
    }

    /// <summary>Removes intake from today, never below zero. Returns the new total.</summary>
    public int Remove(int ml)
    {
        if (ml <= 0) return TodayMl;
        return Change(-ml);
    }

    /// <summary>Progress from 0 to 1, for the monochrome bar.</summary>
    public double Progress => Math.Min(1.0, (double)TodayMl / Math.Max(GlassMl, TargetMl));

    private int Change(int delta)
    {
        lock (_gate)
        {
            var key = Key(_now().Date);
            int current = Data.Days.TryGetValue(key, out var v) ? v : 0;
            int next = Math.Max(0, current + delta);
            Data.Days[key] = next;
            Prune(_now().Date);
            Save();
            Changed?.Invoke(this, EventArgs.Empty);
            return next;
        }
    }

    private void Prune(DateTime today)
    {
        var cutoff = today.AddDays(-KeepDays);
        foreach (var key in Data.Days.Keys.ToList())
        {
            if (DateTime.TryParse(key, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var day) && day < cutoff)
            {
                Data.Days.Remove(key);
            }
        }
    }

    private static string Key(DateTime date) => date.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private HydrationFile Data
    {
        get
        {
            if (_data != null) return _data;
            try
            {
                if (File.Exists(_path))
                {
                    _data = JsonSerializer.Deserialize<HydrationFile>(File.ReadAllText(_path), Json);
                }
            }
            catch (Exception ex)
            {
                TransactionLogger.Warn("Hydration file unreadable, starting fresh: " + ex.Message);
                QuarantineUnreadable(_path);
            }
            _data ??= new HydrationFile();
            _data.Days ??= new Dictionary<string, int>();
            if (_data.TargetMl <= 0) _data.TargetMl = DefaultTargetMl;
            return _data;
        }
    }

    /// <summary>
    /// Moves a file that could not be read to a timestamped sibling so the next save cannot overwrite it.
    /// The user's data stays on disk for manual recovery.
    /// </summary>
    internal static void QuarantineUnreadable(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            string target = Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path) + ".unreadable-" + stamp + Path.GetExtension(path));
            File.Move(path, target);
            TransactionLogger.Warn("Unreadable file kept at " + target);
        }
        catch (Exception ex)
        {
            TransactionLogger.Warn("Could not keep unreadable file: " + ex.Message);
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
        catch (Exception ex)
        {
            TransactionLogger.Warn("Hydration save failed: " + ex.Message);
        }
    }

    private sealed class HydrationFile
    {
        public int TargetMl { get; set; } = DefaultTargetMl;
        public Dictionary<string, int> Days { get; set; } = new();
    }
}
