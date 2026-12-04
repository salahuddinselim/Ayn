using System;
using System.Threading;
using System.Windows.Threading;

namespace Ayn.Tests;

/// <summary>
/// One shared STA thread with a dispatcher for WPF tests. WPF keeps a list of the dispatchers that use a shared
/// (unfrozen) brush such as the theme text colour. Each test on a new thread added to that list, and a later test on
/// another thread then failed with an index error. Running them all on one thread avoids that.
/// </summary>
internal static class StaTestThread
{
    private static readonly Lazy<Dispatcher> Host = new(() =>
    {
        Dispatcher dispatcher = null;
        using var ready = new ManualResetEventSlim(false);
        var thread = new Thread(() =>
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        })
        { IsBackground = true, Name = "Ayn WPF test UI thread" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        return dispatcher;
    });

    /// <summary>Runs the body on the shared UI thread, then pumps it briefly, and rethrows any failure.</summary>
    public static void Run(Action action)
    {
        Exception failure = null;
        Host.Value.Invoke(() =>
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                action();
                Pump(TimeSpan.FromMilliseconds(500));
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        if (failure != null) throw new Exception("STA test failed", failure);
    }

    private static void Pump(TimeSpan duration)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher.CurrentDispatcher) { Interval = duration };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
