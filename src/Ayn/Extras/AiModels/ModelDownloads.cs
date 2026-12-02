using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ayn.Agent.Models;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// Runs at most one download per model. A download starts only with a <see cref="DownloadConsent"/>, which a button handler
/// creates after the user confirms. Asking again for a model that is already downloading returns the running task.
/// Pausing cancels the transfer and keeps the partial file, so the next start resumes it.
/// Events are raised on the download thread; subscribers marshal to the UI thread themselves.
/// </summary>
public static class ModelDownloads
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, Task> Running = new();
    private static readonly Dictionary<string, CancellationTokenSource> Cancels = new();

    /// <summary>A download has started (not raised for a model that is already running).</summary>
    public static event Action<LocalModel> Started;

    /// <summary>Fraction from 0 to 1.</summary>
    public static event Action<LocalModel, double> Progress;

    /// <summary>The download stopped with an error. The message is safe to show.</summary>
    public static event Action<LocalModel, Exception> Failed;

    /// <summary>The user paused the download. The partial file is kept and will resume.</summary>
    public static event Action<LocalModel> Paused;

    public static bool IsRunning(LocalModel model)
    {
        lock (Gate) return Running.ContainsKey(model.Id);
    }

    /// <summary>Starts the download, or returns the one already running. Completes at once if the file is already installed.</summary>
    public static Task StartAsync(LocalModel model, DownloadConsent consent)
    {
        if (consent == null || consent.ModelId != model.Id)
        {
            throw new ConsentRequiredException(model.Id);
        }
        lock (Gate)
        {
            if (Running.TryGetValue(model.Id, out var running)) return running;
            if (AiModelCatalog.IsDownloaded(model)) return Task.CompletedTask;
            var cts = new CancellationTokenSource();
            Cancels[model.Id] = cts;
            // Task.Run keeps the finally block from running before the entry below is added.
            var task = Task.Run(() => RunAsync(model, cts.Token));
            Running[model.Id] = task;
            Started?.Invoke(model);
            return task;
        }
    }

    /// <summary>Pauses a running download. The partial file stays on disk.</summary>
    public static void Pause(LocalModel model)
    {
        lock (Gate)
        {
            if (Cancels.TryGetValue(model.Id, out var cts)) cts.Cancel();
        }
    }

    private static async Task RunAsync(LocalModel model, CancellationToken ct)
    {
        var installer = new ModelInstaller(AiModelCatalog.ModelsFolder);
        try
        {
            var progress = new Progress<DownloadProgress>(p =>
            {
                if (p.Total > 0) Progress?.Invoke(model, (double)p.Received / p.Total);
            });
            await installer.DownloadAsync(model.ToSpec(), DownloadConsent.Given(model.Id), progress, ct);
            VoiceLog.Info("Downloaded and verified " + model.FileName);
        }
        catch (OperationCanceledException)
        {
            VoiceLog.Info("Paused download of " + model.FileName + " (partial file kept)");
            Paused?.Invoke(model);
        }
        catch (Exception ex)
        {
            // Covers checksum mismatch (the file is already quarantined), network errors and size mismatch.
            VoiceLog.Error("Download failed for " + model.FileName, ex);
            Failed?.Invoke(model, ex);
        }
        finally
        {
            lock (Gate)
            {
                Running.Remove(model.Id);
                if (Cancels.TryGetValue(model.Id, out var cts))
                {
                    cts.Dispose();
                    Cancels.Remove(model.Id);
                }
            }
        }
    }
}
