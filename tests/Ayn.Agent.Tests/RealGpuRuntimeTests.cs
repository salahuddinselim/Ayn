using System.Diagnostics;
using System.Text;
using Ayn.Agent;
using Ayn.Agent.Inference;
using Ayn.Agent.Models;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>
/// Real llama-server checks on real hardware. Each test runs only when its environment variables are set, so a machine
/// without them still passes. Variables: AYN_TEST_GGUF (a model), AYN_TEST_LLAMA_DIR (CPU build), AYN_TEST_CUDA_DIR and
/// AYN_TEST_VULKAN_DIR (GPU builds), AYN_TEST_REAL_GPU_INSTALL=1 (download and verify the GPU builds from GitHub),
/// AYN_TEST_BENCH_OUT (write a benchmark file there).
/// </summary>
public class RealGpuRuntimeTests
{
    private static string? Env(string name) => Environment.GetEnvironmentVariable(name);

    private static readonly IReadOnlyList<AynMessage> Question = new[] { new AynMessage("user", "Count from one to five.") };

    private static async Task<(int tokens, double seconds, string text)> AskAsync(InferenceRuntimeManager runtime, string model, RuntimeBackend backend, int maxTokens, IReadOnlyList<AynMessage>? prompt = null)
    {
        var provider = new RuntimeInferenceProvider(runtime, () => model, new ModelPathRules(new[] { Path.GetDirectoryName(model)! }), 2048, () => backend);
        var text = new StringBuilder();
        int pieces = 0;
        var sw = Stopwatch.StartNew();
        await foreach (var piece in provider.StreamChatAsync(prompt ?? Question, new InferenceOptions(maxTokens), CancellationToken.None))
        {
            text.Append(piece);
            pieces++;
        }
        return (pieces, sw.Elapsed.TotalSeconds, text.ToString());
    }

    private static readonly IReadOnlyList<AynMessage> LongPrompt = new[] { new AynMessage("user", "Write a detailed, continuous essay of at least 300 words about how tea spread around the world.") };

    private static InferenceRuntimeManager Manager(string? cpu, string? cuda, string? vulkan) =>
        new(b => b switch
        {
            RuntimeBackend.Cpu => cpu,
            RuntimeBackend.Cuda => cuda,
            RuntimeBackend.Vulkan => vulkan,
            _ => null,
        });

    [Fact]
    public async Task Cuda_LoadsOnTheGpu_StreamsAReply_AndUnloads()
    {
        var model = Env("AYN_TEST_GGUF");
        var cuda = Env("AYN_TEST_CUDA_DIR");
        if (model == null || cuda == null) return;
        using var runtime = Manager(null, cuda, null);

        long before = GpuMemoryUsedMiB();
        await runtime.EnsureLoadedAsync(model, 2048, RuntimeBackend.Cuda, CancellationToken.None);
        long during = GpuMemoryUsedMiB();

        Assert.Equal(RuntimeBackend.Cuda, runtime.ActiveBackend);
        Assert.Null(runtime.FallbackReason);
        // The model is on the GPU when the GPU memory in use rises by about the size of the model.
        Assert.True(during - before > 200, "GPU memory did not rise (before " + before + " MiB, during " + during + " MiB).");
        var (tokens, _, text) = await AskAsync(runtime, model, RuntimeBackend.Cuda, 24);
        Assert.True(tokens > 0 && !string.IsNullOrWhiteSpace(text));
        int? pid = runtime.ProcessId;
        await runtime.UnloadAsync();
        Assert.Null(runtime.ProcessId);
        Assert.False(pid.HasValue && ProcessAlive(pid.Value));
    }

    [Fact]
    public async Task Vulkan_LoadsOnTheGpu_AndStreamsAReply()
    {
        var model = Env("AYN_TEST_GGUF");
        var vulkan = Env("AYN_TEST_VULKAN_DIR");
        if (model == null || vulkan == null) return;
        using var runtime = Manager(null, null, vulkan);

        await runtime.EnsureLoadedAsync(model, 2048, RuntimeBackend.Vulkan, CancellationToken.None);

        Assert.Equal(RuntimeBackend.Vulkan, runtime.ActiveBackend);
        Assert.Contains(runtime.RecentOutput, line => line.Contains("Vulkan", StringComparison.OrdinalIgnoreCase));
        var (tokens, _, _) = await AskAsync(runtime, model, RuntimeBackend.Vulkan, 24);
        Assert.True(tokens > 0);
        await runtime.UnloadAsync();
    }

    [Fact]
    public async Task Cuda_NotInstalled_FallsBackToCpu_OnRealHardware()
    {
        var model = Env("AYN_TEST_GGUF");
        var cpu = Env("AYN_TEST_LLAMA_DIR");
        if (model == null || cpu == null) return;
        using var runtime = Manager(cpu, null, null);

        await runtime.EnsureLoadedAsync(model, 2048, RuntimeBackend.Cuda, CancellationToken.None);

        Assert.Equal(RuntimeBackend.Cpu, runtime.ActiveBackend);
        Assert.Contains("CUDA runtime is not installed", runtime.FallbackReason);
        var (tokens, _, _) = await AskAsync(runtime, model, RuntimeBackend.Cuda, 16);
        Assert.True(tokens > 0, "The CPU fallback must still answer.");
        await runtime.UnloadAsync();
    }

    [Fact]
    public async Task Cuda_BuildThatFails_FallsBackToCpu_OnRealHardware()
    {
        var model = Env("AYN_TEST_GGUF");
        var cpu = Env("AYN_TEST_LLAMA_DIR");
        if (model == null || cpu == null) return;
        // A broken GPU build: a server that exits at once. The fallback must still answer on the CPU.
        var broken = Path.Combine(Path.GetTempPath(), "ayn-broken-cuda-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(broken);
        File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "where.exe"), Path.Combine(broken, InferenceRuntimeManager.ServerExecutable));
        using var runtime = Manager(cpu, broken, null);

        await runtime.EnsureLoadedAsync(model, 2048, RuntimeBackend.Cuda, CancellationToken.None);

        Assert.Equal(RuntimeBackend.Cpu, runtime.ActiveBackend);
        Assert.Contains("could not load this model", runtime.FallbackReason);
        await runtime.UnloadAsync();
        Directory.Delete(broken, recursive: true);
    }

    [Fact]
    public async Task Cuda_SwitchingModels_UnloadsThePreviousOne()
    {
        var model = Env("AYN_TEST_GGUF");
        var cuda = Env("AYN_TEST_CUDA_DIR");
        if (model == null || cuda == null) return;
        var dir = Path.Combine(Path.GetTempPath(), "ayn-switch-cuda-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var second = Path.Combine(dir, "second.gguf");
        File.Copy(model, second);
        using var runtime = Manager(null, cuda, null);

        await runtime.EnsureLoadedAsync(model, 2048, RuntimeBackend.Cuda, CancellationToken.None);
        int first = runtime.ProcessId!.Value;
        await runtime.EnsureLoadedAsync(second, 2048, RuntimeBackend.Cuda, CancellationToken.None);

        Assert.Equal(RuntimeBackend.Cuda, runtime.ActiveBackend);
        Assert.False(ProcessAlive(first), "The previous model's server was still running.");
        await runtime.UnloadAsync();
        Directory.Delete(dir, recursive: true);
    }

    /// <summary>Installs the real CUDA and Vulkan builds from GitHub into the paths given in the environment, and checks them.</summary>
    [Fact]
    public async Task RealInstall_DownloadsVerifiesAndExtracts_CudaAndVulkan()
    {
        if (Env("AYN_TEST_REAL_GPU_INSTALL") != "1") return;
        var root = Env("AYN_TEST_RUNTIME_ROOT") ?? Path.Combine(Path.GetTempPath(), "ayn-gpu-install");
        var packages = Path.Combine(root, "runtime-packages");

        foreach (var backend in new[] { RuntimeBackend.Vulkan, RuntimeBackend.Cuda })
        {
            var folder = Path.Combine(root, "runtime", backend.ToString().ToLowerInvariant());
            if (!RuntimePackageInstaller.IsInstalled(folder))
            {
                await RuntimePackageInstaller.InstallAsync(backend, DownloadConsent.Given(RuntimePackageInstaller.ConsentId(backend)),
                    packages, folder, null, CancellationToken.None);
            }
            Assert.True(RuntimePackageInstaller.IsInstalled(folder), backend + " did not install.");
        }
    }

    /// <summary>Loads the same model on CPU, Vulkan and CUDA and records the speed. Writes the result to AYN_TEST_BENCH_OUT.</summary>
    [Fact]
    public async Task Benchmark_CpuVersusGpu()
    {
        var model = Env("AYN_TEST_GGUF");
        var outPath = Env("AYN_TEST_BENCH_OUT");
        if (model == null || outPath == null) return;
        var cpu = Env("AYN_TEST_LLAMA_DIR");
        var cuda = Env("AYN_TEST_CUDA_DIR");
        var vulkan = Env("AYN_TEST_VULKAN_DIR");
        var lines = new List<string> { "Model: " + Path.GetFileName(model) + " (" + new FileInfo(model).Length / 1048576 + " MB)" };

        foreach (var (backend, dir) in new (RuntimeBackend, string?)[] { (RuntimeBackend.Cpu, cpu), (RuntimeBackend.Vulkan, vulkan), (RuntimeBackend.Cuda, cuda) })
        {
            if (dir == null) continue;
            using var runtime = Manager(cpu, cuda, vulkan);
            var sw = Stopwatch.StartNew();
            await runtime.EnsureLoadedAsync(model, 2048, backend, CancellationToken.None);
            double load = sw.Elapsed.TotalSeconds;
            // Warm-up, then a timed run of about 128 tokens.
            await AskAsync(runtime, model, backend, 8);
            var (tokens, seconds, _) = await AskAsync(runtime, model, backend, 128, LongPrompt);
            lines.Add(backend + " (active " + runtime.ActiveBackend + "): load " + load.ToString("0.0") + " s, "
                + tokens + " tokens in " + seconds.ToString("0.00") + " s = " + (tokens / seconds).ToString("0.0") + " tokens/s"
                + (runtime.FallbackReason != null ? "  [fallback: " + runtime.FallbackReason + "]" : ""));
            await runtime.UnloadAsync();
        }
        File.WriteAllLines(outPath, lines);
    }

    /// <summary>GPU memory in use, from nvidia-smi. Returns 0 when nvidia-smi is not available.</summary>
    private static long GpuMemoryUsedMiB()
    {
        try
        {
            var info = new ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using var p = Process.Start(info)!;
            string text = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(3000);
            string firstLine = text.Split('\n')[0].Trim();
            return long.TryParse(firstLine, out long mib) ? mib : 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static bool ProcessAlive(int pid)
    {
        try
        {
            return !Process.GetProcessById(pid).HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
