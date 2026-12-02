using System.IO.Compression;
using Ayn.Agent;
using Ayn.Agent.Inference;
using Ayn.Agent.Models;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>Backend choice, GPU reading, package catalogue, consent and archive safety. No GPU is needed for these.</summary>
public class BackendTests
{
    private const long Gb = 1024L * 1024 * 1024;
    private static readonly GpuInfo Rtx3060 = new("NVIDIA GeForce RTX 3060", "NVIDIA", 12 * Gb, "617.14");

    private static BackendInputs Inputs(IReadOnlyList<GpuInfo>? gpus = null, bool vulkanLoader = true,
        params RuntimeBackend[] installed) =>
        new(gpus ?? new[] { Rtx3060 }, vulkanLoader, new HashSet<RuntimeBackend>(installed), "auto", 2 * Gb);

    // ---- Backend selection ----

    [Fact]
    public void Auto_UsesCuda_OnAnNvidiaGpu_WhenItsRuntimeIsInstalled()
    {
        var decision = BackendSelector.Choose(Inputs(installed: new[] { RuntimeBackend.Cuda, RuntimeBackend.Vulkan }));
        Assert.Equal(RuntimeBackend.Cuda, decision.Backend);
    }

    [Fact]
    public void Auto_UsesVulkan_WhenCudaIsNotInstalled()
    {
        var decision = BackendSelector.Choose(Inputs(installed: new[] { RuntimeBackend.Vulkan }));
        Assert.Equal(RuntimeBackend.Vulkan, decision.Backend);
    }

    [Fact]
    public void Auto_FallsBackToCpu_WithAReasonThatNamesTheMissingRuntime()
    {
        var decision = BackendSelector.Choose(Inputs());
        Assert.Equal(RuntimeBackend.Cpu, decision.Backend);
        Assert.Contains("CUDA runtime is not installed", decision.Reason);
    }

    [Fact]
    public void Auto_UsesCpu_WhenNoGpuIsFound()
    {
        var decision = BackendSelector.Choose(new BackendInputs(Array.Empty<GpuInfo>(), false, new HashSet<RuntimeBackend>(), "auto", Gb));
        Assert.Equal(RuntimeBackend.Cpu, decision.Backend);
        Assert.Contains("no GPU", decision.Reason);
    }

    [Fact]
    public void Override_Cpu_AlwaysUsesCpu()
    {
        var decision = BackendSelector.Choose(new BackendInputs(new[] { Rtx3060 }, true,
            new HashSet<RuntimeBackend> { RuntimeBackend.Cuda }, "cpu", 2 * Gb));
        Assert.Equal(RuntimeBackend.Cpu, decision.Backend);
        Assert.Contains("Set to CPU", decision.Reason);
    }

    [Fact]
    public void Override_Cuda_WithoutTheRuntime_FallsBackToCpu_AndSaysWhy()
    {
        var decision = BackendSelector.Choose(new BackendInputs(new[] { Rtx3060 }, true, new HashSet<RuntimeBackend>(), "cuda", 2 * Gb));
        Assert.Equal(RuntimeBackend.Cpu, decision.Backend);
        Assert.Contains("CUDA is not usable", decision.Reason);
    }

    [Fact]
    public void OldDriver_IsNotUsedForCuda()
    {
        var old = new GpuInfo("NVIDIA GeForce GTX 980", "NVIDIA", 4 * Gb, "511.79");
        var decision = BackendSelector.Choose(new BackendInputs(new[] { old }, true, new HashSet<RuntimeBackend> { RuntimeBackend.Cuda }, "auto", Gb));
        Assert.NotEqual(RuntimeBackend.Cuda, decision.Backend);
        Assert.Contains("older than", BackendSelector.CudaProblem(new BackendInputs(new[] { old }, true,
            new HashSet<RuntimeBackend> { RuntimeBackend.Cuda }, "auto", Gb)));
    }

    [Fact]
    public void ModelTooBigForTheGpu_StaysOnCpu()
    {
        var small = new GpuInfo("NVIDIA GeForce GTX 1650", "NVIDIA", 4 * Gb, "617.14");
        var problem = BackendSelector.FitProblem(small, 6 * Gb);
        Assert.NotNull(problem);
        Assert.Contains("needs about", problem);
        Assert.Equal(RuntimeBackend.Cpu, BackendSelector.Choose(new BackendInputs(new[] { small }, true,
            new HashSet<RuntimeBackend> { RuntimeBackend.Cuda }, "auto", 6 * Gb)).Backend);
    }

    [Fact]
    public void UnknownGpuMemory_IsNotTrustedForTheModel()
    {
        var unknown = new GpuInfo("NVIDIA GeForce RTX 3060", "NVIDIA", 0, "617.14");
        Assert.NotNull(BackendSelector.FitProblem(unknown, Gb));
    }

    [Fact]
    public void Rtx3060_IsRecognisedAsTwelveGigabytes_NotTheCappedFour()
    {
        var line = GpuDetection.ParseNvidiaSmiLine("NVIDIA GeForce RTX 3060, 617.14, 12288");
        Assert.NotNull(line);
        Assert.Equal(12 * Gb, line!.VramBytes);
        Assert.Equal("617.14", line.DriverVersion);
        Assert.Equal("NVIDIA", line.Vendor);
    }

    [Fact]
    public void Override_Vulkan_WithoutTheLoader_FallsBackToCpu()
    {
        var amd = new GpuInfo("AMD Radeon RX 6600", "AMD", 8 * Gb, null);
        var decision = BackendSelector.Choose(new BackendInputs(new[] { amd }, false, new HashSet<RuntimeBackend> { RuntimeBackend.Vulkan }, "vulkan", Gb));
        Assert.Equal(RuntimeBackend.Cpu, decision.Backend);
        Assert.Contains("Vulkan loader", decision.Reason);
    }

    [Fact]
    public void Report_NamesTheGpuAndTheInstalledRuntimes()
    {
        var decision = BackendSelector.Choose(Inputs(installed: new[] { RuntimeBackend.Cuda }));
        Assert.Contains("RTX 3060", decision.Report);
        Assert.Contains("12.0 GB", decision.Report);
        Assert.Contains("Cuda", decision.Report);
    }

    // ---- GPU reading ----

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("NVIDIA GeForce RTX 3060, 617.14, notanumber")]
    public void MalformedNvidiaSmiLines_AreIgnored(string line)
    {
        Assert.Null(GpuDetection.ParseNvidiaSmiLine(line));
    }

    [Fact]
    public void RegistryMemory_ReadsTheFull64BitValue()
    {
        long twelve = 12 * Gb;
        Assert.Equal(twelve, GpuDetection.VramFromRegistry(twelve));
        Assert.Equal(twelve, GpuDetection.VramFromRegistry(BitConverter.GetBytes((ulong)twelve)));
        Assert.Equal(0, GpuDetection.VramFromRegistry(null));
        Assert.Equal(0, GpuDetection.VramFromRegistry(new byte[2]));
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 3060", "NVIDIA")]
    [InlineData("AMD Radeon RX 7600", "AMD")]
    [InlineData("Intel(R) UHD Graphics", "Intel")]
    [InlineData("Microsoft Basic Display", "Other")]
    public void Vendor_IsReadFromTheName(string name, string vendor)
    {
        Assert.Equal(vendor, GpuDetection.VendorOf(name));
    }

    // ---- Packages and consent ----

    [Fact]
    public void Packages_AreGitHubReleaseAssetsWithPinnedChecksums()
    {
        foreach (var backend in new[] { RuntimeBackend.Cuda, RuntimeBackend.Vulkan })
        {
            foreach (var package in RuntimePackages.For(backend))
            {
                Assert.StartsWith("https://github.com/ggml-org/llama.cpp/releases/download/", package.Url);
                Assert.True(ModelFiles.IsSha256Hex(package.Sha256Hex));
                Assert.True(package.ExpectedBytes > 1_000_000);
            }
        }
        Assert.Equal(2, RuntimePackages.For(RuntimeBackend.Cuda).Count);
        Assert.Single(RuntimePackages.For(RuntimeBackend.Vulkan));
        Assert.Empty(RuntimePackages.For(RuntimeBackend.Cpu));
    }

    [Fact]
    public async Task InstallingWithoutTheBackendConsent_DownloadsNothing()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ayn-pkg-" + Guid.NewGuid().ToString("N"));
        await Assert.ThrowsAsync<ConsentRequiredException>(() => RuntimePackageInstaller.InstallAsync(
            RuntimeBackend.Vulkan, DownloadConsent.Given("runtime:cuda"), folder, Path.Combine(folder, "vulkan"), null, CancellationToken.None));
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task TheCpuBuild_IsNeverDownloaded()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => RuntimePackageInstaller.InstallAsync(
            RuntimeBackend.Cpu, DownloadConsent.Given("runtime:cpu"), "x", "y", null, CancellationToken.None));
    }

    [Fact]
    public void ArchiveWithAPathOutsideItsFolder_IsRefused()
    {
        var root = Path.Combine(Path.GetTempPath(), "ayn-zip-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var zipPath = Path.Combine(root, "evil.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("../escaped.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("x");
        }
        var destination = Path.Combine(root, "dest");
        Directory.CreateDirectory(destination);

        Assert.Throws<ModelDownloadException>(() => ZipSafety.ExtractSafely(zipPath, destination));
        Assert.False(File.Exists(Path.Combine(root, "escaped.txt")));
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void NormalArchive_IsExtracted()
    {
        var root = Path.Combine(Path.GetTempPath(), "ayn-zip-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var zipPath = Path.Combine(root, "ok.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("bin/tool.dll");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("ok");
        }
        var destination = Path.Combine(root, "dest");
        Directory.CreateDirectory(destination);

        ZipSafety.ExtractSafely(zipPath, destination);
        Assert.True(File.Exists(Path.Combine(destination, "bin", "tool.dll")));
        Directory.Delete(root, recursive: true);
    }

    // ---- Fallback to the CPU when the GPU build cannot load the model ----

    /// <summary>A stand-in server that exits at once, so a load fails the way a broken GPU build does.</summary>
    private static string FailingServerDirectory()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ayn-failing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "where.exe"),
            Path.Combine(dir, InferenceRuntimeManager.ServerExecutable));
        return dir;
    }

    private static string ModelFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "ayn-fallback-" + Guid.NewGuid().ToString("N") + ".gguf");
        File.WriteAllBytes(path, new byte[1024]);
        return path;
    }

    [Fact]
    public async Task GpuNotInstalled_FallsBackToTheCpuBuild_AndKeepsTheReason()
    {
        var cpu = FailingServerDirectory();
        var model = ModelFile();
        using var runtime = new InferenceRuntimeManager(b => b == RuntimeBackend.Cpu ? cpu : null);

        // The CPU build here is a stand-in that fails to load, so the fallback itself is what this test checks.
        var ex = await Assert.ThrowsAsync<InferenceException>(() =>
            runtime.EnsureLoadedAsync(model, 2048, RuntimeBackend.Cuda, CancellationToken.None));

        Assert.Equal(InferenceErrorKind.RuntimeCrashed, ex.Kind);
        Assert.NotNull(runtime.FallbackReason);
        Assert.Contains("CUDA runtime is not installed", runtime.FallbackReason);
        Assert.Contains("CPU", runtime.FallbackReason);
    }

    [Fact]
    public async Task GpuBuildThatFailsToLoad_FallsBackToCpu_AndSaysWhy()
    {
        var gpu = FailingServerDirectory();
        var cpu = FailingServerDirectory();
        var model = ModelFile();
        using var runtime = new InferenceRuntimeManager(b => b switch
        {
            RuntimeBackend.Vulkan => gpu,
            RuntimeBackend.Cpu => cpu,
            _ => null,
        });

        var ex = await Assert.ThrowsAsync<InferenceException>(() =>
            runtime.EnsureLoadedAsync(model, 2048, RuntimeBackend.Vulkan, CancellationToken.None));

        // The GPU build failed, so the CPU build was tried and also failed. The reason records the GPU failure.
        Assert.Equal(InferenceErrorKind.RuntimeCrashed, ex.Kind);
        Assert.Contains("could not load this model", runtime.FallbackReason);
        Assert.Null(runtime.ActiveBackend);
    }

    [Fact]
    public async Task NoRuntimeAtAll_IsReportedAsMissing_NotAsACrash()
    {
        var model = ModelFile();
        using var runtime = new InferenceRuntimeManager(_ => null);
        var ex = await Assert.ThrowsAsync<InferenceException>(() =>
            runtime.EnsureLoadedAsync(model, 2048, RuntimeBackend.Cuda, CancellationToken.None));
        Assert.Equal(InferenceErrorKind.RuntimeMissing, ex.Kind);
    }

    [Fact]
    public void Arguments_OffloadToTheGpuOnlyWhenAsked()
    {
        var cpuArgs = InferenceRuntimeManager.BuildArguments("m.gguf", 1, 2048, 4);
        Assert.Equal("0", cpuArgs[cpuArgs.ToList().IndexOf("-ngl") + 1]);
        var gpuArgs = InferenceRuntimeManager.BuildArguments("m.gguf", 1, 2048, 4, 999);
        Assert.Equal("999", gpuArgs[gpuArgs.ToList().IndexOf("-ngl") + 1]);
    }
}
