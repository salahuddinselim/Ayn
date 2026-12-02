using System.Globalization;

namespace Ayn.Agent.Inference;

/// <summary>Everything the Graphics section shows, already in plain words. The settings page only lays it out.</summary>
public sealed record GraphicsStatus(
    string Gpu,
    string Vram,
    string Driver,
    string Runtimes,
    string Active,
    string Why,
    string? Warning,
    bool CudaInstalled,
    bool VulkanInstalled);

public static class GraphicsStatusBuilder
{
    /// <param name="inputs">The hardware and installed runtimes, as the selector saw them.</param>
    /// <param name="decision">The backend chosen for the next load.</param>
    /// <param name="activeNow">The backend the server is running now, or null when nothing is loaded.</param>
    /// <param name="fallbackReason">Set when the GPU was asked for but the CPU is used. Null otherwise.</param>
    /// <param name="state">The runtime's state.</param>
    /// <param name="lastError">The runtime's last error, shown when it crashed.</param>
    public static GraphicsStatus Build(BackendInputs inputs, BackendDecision decision, RuntimeBackend? activeNow,
        string? fallbackReason, RuntimeState state, string? lastError)
    {
        var gpu = inputs.Gpus.OrderByDescending(g => g.VramBytes).FirstOrDefault();
        string gpuName = gpu?.Name ?? "No GPU found";
        string vram = gpu == null || gpu.VramBytes <= 0 ? "Unknown" : Gb(gpu.VramBytes) + " GB";
        string driver = gpu?.DriverVersion ?? "Not reported";

        var installed = new List<string>();
        if (inputs.Installed.Contains(RuntimeBackend.Cuda)) installed.Add("CUDA");
        if (inputs.Installed.Contains(RuntimeBackend.Vulkan)) installed.Add("Vulkan");
        string runtimes = installed.Count == 0 ? "CPU only (no GPU runtime downloaded)" : "CPU, " + string.Join(", ", installed);

        string active = activeNow is { } a
            ? Name(a) + " is running the model now"
            : Name(decision.Backend) + " will be used for the next load";

        string? warning = null;
        if (state == RuntimeState.Crashed && lastError != null) warning = lastError;
        else if (fallbackReason != null) warning = fallbackReason;

        return new GraphicsStatus(
            gpuName,
            vram,
            driver,
            runtimes,
            active,
            decision.Reason,
            warning,
            inputs.Installed.Contains(RuntimeBackend.Cuda),
            inputs.Installed.Contains(RuntimeBackend.Vulkan));
    }

    public static string Name(RuntimeBackend backend) => backend switch
    {
        RuntimeBackend.Cuda => "CUDA (NVIDIA GPU)",
        RuntimeBackend.Vulkan => "Vulkan (GPU)",
        _ => "CPU",
    };

    private static string Gb(long bytes) => (bytes / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture);
}
