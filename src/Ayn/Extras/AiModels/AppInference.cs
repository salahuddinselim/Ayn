using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ayn.Agent;
using Ayn.Agent.Inference;
using WindowsBuddy.Services;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// The app's single inference stack: one llama-server runtime and one provider, used by both the chat and voice.
/// The backend (CPU, CUDA or Vulkan) is chosen from the hardware and what is installed, and the choice can be overridden
/// in AI settings. The model is the one chosen in Settings, or the first installed one. Only Ayn's models folder is loaded from.
/// </summary>
public static class AppInference
{
    private const int ContextTokens = 2048;
    private static readonly TimeSpan DecisionLifetime = TimeSpan.FromSeconds(30);
    private static readonly object DecisionGate = new();
    private static (DateTime At, BackendDecision Decision)? _decision;

    /// <summary>Downloaded GPU builds live here, next to the bundled CPU build.</summary>
    public static string RuntimeRoot => Path.Combine(AppPaths.DataDir, "runtime");

    /// <summary>Where the downloaded GPU archives are kept until they are extracted.</summary>
    public static string PackagesFolder => Path.Combine(AppPaths.DataDir, "runtime-packages");

    public static string BackendFolder(RuntimeBackend backend) =>
        backend == RuntimeBackend.Cpu ? InferenceRuntimeManager.DefaultRuntimeDirectory
            : Path.Combine(RuntimeRoot, backend.ToString().ToLowerInvariant());

    private static readonly Lazy<InferenceRuntimeManager> RuntimeLazy = new(() =>
    {
        var runtime = new InferenceRuntimeManager(backend => BackendFolder(backend));
        // Stop the runtime when Ayn exits. The kill-on-close job also covers a hard crash of Ayn.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => runtime.Dispose();
        return runtime;
    });

    private static readonly Lazy<IInferenceProvider> ProviderLazy = new(() => new RuntimeInferenceProvider(
        RuntimeLazy.Value,
        SelectModelPath,
        new ModelPathRules(new[] { AiModelCatalog.ModelsFolder }),
        ContextTokens,
        () => Decide().Backend));

    public static InferenceRuntimeManager Runtime => RuntimeLazy.Value;

    public static IInferenceProvider Provider => ProviderLazy.Value;

    /// <summary>The user's backend choice: auto, cpu, cuda or vulkan.</summary>
    public static string BackendOverride => AynExtrasService.Instance.Config.InferenceBackend ?? "auto";

    /// <summary>
    /// The backend to use now and why. Hardware is read at most every 30 seconds. Call <see cref="InvalidateDecision"/> after
    /// a GPU runtime is installed or the setting changes.
    /// </summary>
    public static BackendDecision Decide()
    {
        lock (DecisionGate)
        {
            if (_decision is { } cached && DateTime.UtcNow - cached.At < DecisionLifetime) return cached.Decision;
            var decision = BackendSelector.Choose(CurrentInputs());
            _decision = (DateTime.UtcNow, decision);
            return decision;
        }
    }

    public static void InvalidateDecision()
    {
        lock (DecisionGate) _decision = null;
    }

    /// <summary>The hardware and installed backends as the selector sees them, for the settings page.</summary>
    public static BackendInputs CurrentInputs()
    {
        var installed = new System.Collections.Generic.HashSet<RuntimeBackend>();
        foreach (var backend in new[] { RuntimeBackend.Cuda, RuntimeBackend.Vulkan })
        {
            if (RuntimePackageInstaller.IsInstalled(BackendFolder(backend))) installed.Add(backend);
        }
        var modelPath = SelectModelPath();
        long modelBytes = modelPath != null && File.Exists(modelPath) ? new FileInfo(modelPath).Length : 0;
        return new BackendInputs(GpuDetection.Detect(), GpuDetection.HasVulkanLoader(), installed, BackendOverride, modelBytes);
    }

    /// <summary>
    /// The model to load: the one chosen in Settings if it is installed, otherwise the first installed catalogue model,
    /// otherwise any .gguf file the user imported into the models folder. Quarantined files are never chosen.
    /// </summary>
    public static string? SelectModelPath()
    {
        var chosen = AynExtrasService.Instance.Config.AiModelId;
        var fromCatalogue = AiModelCatalog.All.FirstOrDefault(m => m.Id == chosen && AiModelCatalog.IsDownloaded(m))
            ?? AiModelCatalog.All.FirstOrDefault(AiModelCatalog.IsDownloaded);
        if (fromCatalogue != null) return AiModelCatalog.PathFor(fromCatalogue);

        if (!Directory.Exists(AiModelCatalog.ModelsFolder)) return null;
        return Directory.EnumerateFiles(AiModelCatalog.ModelsFolder, "*.gguf", SearchOption.TopDirectoryOnly)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    /// <summary>Sends one system prompt and one user message, and returns the whole reply.</summary>
    public static async Task<string> AskAsync(string systemPrompt, string userText, int maxTokens, CancellationToken ct)
    {
        var messages = new[]
        {
            new AynMessage("system", systemPrompt),
            new AynMessage("user", userText),
        };
        var reply = new StringBuilder();
        await foreach (var piece in Provider.StreamChatAsync(messages, new InferenceOptions(maxTokens), ct))
        {
            reply.Append(piece);
        }
        return reply.ToString().Trim();
    }
}
