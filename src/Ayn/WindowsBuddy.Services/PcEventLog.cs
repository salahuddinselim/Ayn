using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;

namespace WindowsBuddy.Services;

/// <summary>Reads boot, shutdown, sleep and wake entries from the Windows System event log. Read-only.</summary>
public static class PcEventLog
{
    private const string Query =
        "*[System[(EventID=6005 or EventID=6006 or EventID=6008 or EventID=1074 " +
        "or (Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=42 or EventID=1)) " +
        // Wake from sleep is logged by Power-Troubleshooter (ID 1) on many PCs, not Kernel-Power.
        "or (Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1)) " +
        "and TimeCreated[@SystemTime>='{0}']]]";

    public static List<PowerEvent> ReadSince(DateTime sinceLocal)
    {
        var list = new List<PowerEvent>();
        var since = sinceLocal.ToUniversalTime().ToString("o");
        var query = new EventLogQuery("System", PathType.LogName, string.Format(Query, since));
        using var reader = new EventLogReader(query);
        for (EventRecord rec = reader.ReadEvent(); rec != null; rec = reader.ReadEvent())
        {
            using (rec)
            {
                var kind = PcUptime.KindFor(rec.Id, rec.ProviderName);
                if (kind.HasValue && rec.TimeCreated.HasValue)
                {
                    list.Add(new PowerEvent(rec.TimeCreated.Value, kind.Value));
                }
            }
        }
        list.Sort((a, b) => a.Time.CompareTo(b.Time));
        return list;
    }
}
