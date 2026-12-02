using System.Net.Http;
using Ayn.Agent.Models;
namespace Ayn.Agent.Inference;

/// <summary>Turns an inference failure into the message and recovery step shown in the chat. Never includes the prompt.</summary>
public static class InferenceDiagnostics
{
    public static string Describe(Exception ex)
    {
        if (ex is InferenceException known)
        {
            return known.Kind switch
            {
                InferenceErrorKind.RuntimeMissing => known.Message,
                InferenceErrorKind.RuntimeFailedToStart => "The chat runtime could not start. Press Retry. If it keeps failing, restart Ayn.",
                InferenceErrorKind.RuntimeCrashed => "The chat runtime stopped unexpectedly. Ayn is still running. Press Retry.",
                InferenceErrorKind.RuntimeNotRunning => "The chat runtime is not running. Press Retry to start it.",
                InferenceErrorKind.ModelMissing => "No chat model is downloaded yet. Download one in AI Models, then press Retry.",
                InferenceErrorKind.InvalidModel => known.Message,
                InferenceErrorKind.ModelLoading => "The model is still loading. Wait a moment, then press Retry.",
                InferenceErrorKind.InsufficientMemory => known.Message,
                InferenceErrorKind.BackendUnavailable => "This backend is not available on this PC. Ayn will use the CPU.",
                InferenceErrorKind.InferenceFailed => "The model could not finish the reply. Press Retry.",
                InferenceErrorKind.Cancelled => "Generation was cancelled.",
                InferenceErrorKind.ApiFailed => "The chat runtime did not answer. Press Retry.",
                _ => "The reply failed. Press Retry to try again.",
            };
        }
        if (ex is HttpRequestException)
        {
            return "The chat runtime did not answer. Press Retry.";
        }
        return "The reply failed (" + ex.GetType().Name + "). Press Retry to try again.";
    }
}

/// <summary>Messages for the download, checksum and install steps. Each one says what happened and what to do next.</summary>
public static class DownloadDiagnostics
{
    public static string Describe(Exception ex) => ex switch
    {
        Models.IntegrityException i =>
            "The download for " + i.ModelId + " did not match its fixed checksum, so the file was moved to quarantine and not installed. Download it again.",
        Models.ConsentRequiredException =>
            "Confirm the download first. Nothing is downloaded without your confirmation.",
        OperationCanceledException =>
            "Download paused. The partial file is kept. Press Download to resume.",
        Models.ModelDownloadException m => m.Message,
        Models.InvalidModelFileException f => f.Message,
        HttpRequestException =>
            "The download could not connect. Check your internet connection, then press Download to resume.",
        IOException io =>
            "A file could not be written (" + io.Message + "). Check that the disk has free space.",
        _ => "The download failed (" + ex.GetType().Name + "). Press Download to try again.",
    };
}
