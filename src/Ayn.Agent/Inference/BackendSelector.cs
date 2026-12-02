namespace Ayn.Agent.Inference;

/// <summary>What the selector knows when it decides: the hardware, what is installed, the user's choice, and the model size.</summary>
public sealed record BackendInputs(
    IReadOnlyList<GpuInfo> Gpus,
    bool VulkanLoader,
    IReadOnlySet<RuntimeBackend> Installed,
    string Override,
    long ModelBytes);

/// <summary>The backend to try first, and a plain sentence explaining why. The report lists the hardware for the settings page.</summary>
public sealed record BackendDecision(RuntimeBackend Backend, string Reason, string Report);

/// <summary>
/// Chooses the backend from the hardware and what is installed. It never selects a GPU build that is not installed, and it
/// explains every choice. The rules are a pure function, so they are tested without a GPU.
/// </summary>
public static class BackendSelector
{
    /// <summary>Room kept free on the GPU for the context and buffers, on top of the model file.</summary>
    private const long GpuOverheadBytes = 768L * 1024 * 1024;

    public static BackendDecision Choose(BackendInputs input)
    {
        var report = Report(input);
        switch (input.Override)
        {
            case "cpu":
                return new BackendDecision(RuntimeBackend.Cpu, "Set to CPU in AI settings.", report);
            case "cuda":
                {
                    var why = CudaProblem(input);
                    return why == null
                        ? new BackendDecision(RuntimeBackend.Cuda, "Using CUDA, as chosen in AI settings.", report)
                        : new BackendDecision(RuntimeBackend.Cpu, "CUDA is not usable: " + why + " Using the CPU.", report);
                }
            case "vulkan":
                {
                    var why = VulkanProblem(input);
                    return why == null
                        ? new BackendDecision(RuntimeBackend.Vulkan, "Using Vulkan, as chosen in AI settings.", report)
                        : new BackendDecision(RuntimeBackend.Cpu, "Vulkan is not usable: " + why + " Using the CPU.", report);
                }
        }

        // Automatic: NVIDIA with CUDA first, then Vulkan on any GPU, otherwise the CPU.
        if (CudaProblem(input) == null) return new BackendDecision(RuntimeBackend.Cuda, "NVIDIA GPU with the CUDA runtime installed.", report);
        if (VulkanProblem(input) == null) return new BackendDecision(RuntimeBackend.Vulkan, "GPU with the Vulkan runtime installed.", report);

        var reasons = new List<string>();
        if (!input.Gpus.Any(g => g.Vendor == "NVIDIA") && input.Gpus.Count == 0) reasons.Add("no GPU was found");
        if (CudaProblem(input) is { } c) reasons.Add("CUDA: " + c);
        if (VulkanProblem(input) is { } v) reasons.Add("Vulkan: " + v);
        string text = reasons.Count == 0 ? "no GPU runtime is usable" : string.Join(" ", reasons);
        return new BackendDecision(RuntimeBackend.Cpu, "Using the CPU because " + text, report);
    }

    /// <summary>Why CUDA cannot be used, or null when it can.</summary>
    public static string? CudaProblem(BackendInputs input)
    {
        var nvidia = input.Gpus.FirstOrDefault(g => g.Vendor == "NVIDIA");
        if (nvidia == null) return "no NVIDIA GPU is in this PC.";
        if (!input.Installed.Contains(RuntimeBackend.Cuda)) return "the CUDA runtime is not installed. Download it in AI settings to use this GPU.";
        var driver = GpuDetection.ParseDriver(nvidia.DriverVersion);
        if (driver is { } d && d < RuntimePackages.MinimumCudaDriver)
        {
            return "the NVIDIA driver " + nvidia.DriverVersion + " is older than the " + RuntimePackages.MinimumCudaDriver.ToString(System.Globalization.CultureInfo.InvariantCulture) + " that CUDA needs. Update the driver.";
        }
        return FitProblem(nvidia, input.ModelBytes);
    }

    /// <summary>Why Vulkan cannot be used, or null when it can.</summary>
    public static string? VulkanProblem(BackendInputs input)
    {
        if (input.Gpus.Count == 0) return "no GPU is in this PC.";
        if (!input.VulkanLoader) return "the Vulkan loader is not installed on this PC.";
        if (!input.Installed.Contains(RuntimeBackend.Vulkan)) return "the Vulkan runtime is not installed. Download it in AI settings to use the GPU.";
        var best = input.Gpus.OrderByDescending(g => g.VramBytes).First();
        return FitProblem(best, input.ModelBytes);
    }

    /// <summary>Whether the model and its working memory fit in the GPU's memory. Unknown memory is treated as not fitting.</summary>
    public static string? FitProblem(GpuInfo gpu, long modelBytes)
    {
        if (gpu.VramBytes <= 0) return "the GPU memory could not be read, so the model was not moved to it.";
        long need = modelBytes + GpuOverheadBytes;
        if (need > gpu.VramBytes)
        {
            return "the model needs about " + Gb(need) + " GB of GPU memory and " + gpu.Name + " has " + Gb(gpu.VramBytes) + " GB.";
        }
        return null;
    }

    private static string Report(BackendInputs input)
    {
        if (input.Gpus.Count == 0) return "No GPU found. CPU only.";
        var parts = input.Gpus.Select(g =>
            g.Name + " (" + Gb(g.VramBytes) + " GB VRAM" + (g.DriverVersion != null ? ", driver " + g.DriverVersion : "") + ")");
        var installed = input.Installed.Count == 0 ? "no GPU runtime installed" : "installed: " + string.Join(", ", input.Installed.Select(b => b.ToString()));
        return string.Join("; ", parts) + "; " + installed + "; Vulkan loader " + (input.VulkanLoader ? "present" : "missing") + ".";
    }

    private static string Gb(long bytes) => (bytes / 1073741824.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
}
