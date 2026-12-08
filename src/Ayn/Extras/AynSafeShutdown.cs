using System;
using System.Diagnostics;

namespace WindowsBuddy.Extras;

public static class AynSafeShutdown
{
    public static void Run()
    {
        var watch = Stopwatch.StartNew();
        Invoke(() => AynExtrasService.Instance.Dispose(), watch);
        // Declining the agreement must leave the profile as it was: nothing was set up, so there is nothing to save.
        if (!WindowsBuddy.Services.EulaAgreement.IsAccepted) return;
        Invoke(() => AynExtrasService.Instance.Config.Save(), watch);
    }

    private static void Invoke(Action action, Stopwatch watch)
    {
        if (watch.Elapsed > TimeSpan.FromSeconds(2)) return;
        try { action(); }
        catch { }
    }
}
