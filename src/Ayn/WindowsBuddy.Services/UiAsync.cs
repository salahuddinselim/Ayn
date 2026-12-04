using System;
using System.Threading.Tasks;
using WindowsBuddy.Core;

namespace WindowsBuddy.Services;

/// <summary>
/// Runs UI work so that an exception is reported and does not escape to the dispatcher. An exception that escapes an
/// async event handler or a UI continuation closes the whole app, so these handlers are wrapped with this helper.
/// </summary>
public static class UiAsync
{
    /// <summary>Runs an async piece of UI work. A failure is passed to <paramref name="onError"/>, or logged when none is given.</summary>
    public static async Task RunAsync(string name, Func<Task> work, Action<Exception> onError = null)
    {
        try
        {
            await work().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            Report(name, ex, onError);
        }
    }

    /// <summary>Runs synchronous UI work. A failure is passed to <paramref name="onError"/>, or logged when none is given.</summary>
    public static void Run(string name, Action work, Action<Exception> onError = null)
    {
        try
        {
            work();
        }
        catch (Exception ex)
        {
            Report(name, ex, onError);
        }
    }

    private static void Report(string name, Exception ex, Action<Exception> onError)
    {
        if (onError != null)
        {
            try
            {
                onError(ex);
                return;
            }
            catch
            {
            }
        }
        TransactionLogger.Error(name + " failed: " + ex.GetType().Name + ": " + ex.Message, ex);
    }
}
