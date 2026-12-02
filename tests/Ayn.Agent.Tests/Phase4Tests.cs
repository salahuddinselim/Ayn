using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using Ayn.Agent.Inference;
using Ayn.Agent.Models;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>Post-install archive cleanup, quarantine of bad archives, removal, plain-language messages and the Graphics state.</summary>
public class Phase4Tests : IDisposable
{
    private const long Gb = 1024L * 1024 * 1024;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ayn-phase4-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>A fake GitHub that serves one archive for any request.</summary>
    private sealed class ArchiveServer : HttpMessageHandler
    {
        private readonly byte[] _body;
        public ArchiveServer(byte[] body) => _body = body;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_body) };
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, request.RequestUri);
            return Task.FromResult(response);
        }
    }

    private static byte[] MakeZip(params (string Name, string Text)[] files)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in files)
            {
                var entry = zip.CreateEntry(name);
                using var writer = new StreamWriter(entry.Open());
                writer.Write(text);
            }
        }
        return ms.ToArray();
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static RuntimePackage PackageFor(byte[] zip, string? sha = null) =>
        new("test-vulkan", "test-vulkan.zip", "https://github.com/ggml-org/llama.cpp/releases/download/b1/test.zip",
            zip.Length, sha ?? Sha(zip));

    [Fact]
    public async Task AfterASuccessfulInstall_TheDownloadedArchivesAreDeleted()
    {
        var zip = MakeZip(("llama-server.exe", "stand-in"), ("ggml.dll", "stand-in"));
        var packages = Path.Combine(_root, "packages");
        var backend = Path.Combine(_root, "vulkan");

        var result = await RuntimePackageInstaller.InstallPackagesAsync(RuntimeBackend.Vulkan,
            new[] { PackageFor(zip) }, DownloadConsent.Given("runtime:vulkan"), packages, backend, null, CancellationToken.None,
            new ArchiveServer(zip));

        Assert.True(RuntimePackageInstaller.IsInstalled(result));
        Assert.True(File.Exists(Path.Combine(backend, "ggml.dll")));
        Assert.Empty(Directory.GetFiles(packages, "*.zip"));
    }

    [Fact]
    public async Task AChecksumFailure_IsQuarantined_AndNothingIsInstalled()
    {
        var zip = MakeZip(("llama-server.exe", "stand-in"));
        var packages = Path.Combine(_root, "packages");
        var backend = Path.Combine(_root, "vulkan");

        await Assert.ThrowsAsync<IntegrityException>(() => RuntimePackageInstaller.InstallPackagesAsync(RuntimeBackend.Vulkan,
            new[] { PackageFor(zip, sha: new string('f', 64)) }, DownloadConsent.Given("runtime:vulkan"), packages, backend, null,
            CancellationToken.None, new ArchiveServer(zip)));

        Assert.False(Directory.Exists(backend));
        Assert.Empty(Directory.GetFiles(packages, "*.zip"));
        Assert.Single(Directory.GetFiles(Path.Combine(packages, "quarantine")));
    }

    [Fact]
    public async Task ArchiveWithoutTheServer_IsRejected_AndNothingIsLeftBehind()
    {
        var zip = MakeZip(("readme.txt", "no server here"));
        var packages = Path.Combine(_root, "packages");
        var backend = Path.Combine(_root, "vulkan");

        await Assert.ThrowsAsync<ModelDownloadException>(() => RuntimePackageInstaller.InstallPackagesAsync(RuntimeBackend.Vulkan,
            new[] { PackageFor(zip) }, DownloadConsent.Given("runtime:vulkan"), packages, backend, null, CancellationToken.None,
            new ArchiveServer(zip)));

        Assert.False(Directory.Exists(backend));
        Assert.False(Directory.Exists(backend + ".staging-" + "x"));
        Assert.Empty(Directory.EnumerateDirectories(_root).Where(d => d.Contains(".staging-")));
    }

    [Fact]
    public void Remove_DeletesTheBackend_ButNeverTheCpuBuild()
    {
        var backend = Path.Combine(_root, "cuda");
        Directory.CreateDirectory(backend);
        File.WriteAllText(Path.Combine(backend, "llama-server.exe"), "x");

        RuntimePackageInstaller.Remove(RuntimeBackend.Cuda, backend);
        Assert.False(Directory.Exists(backend));
        Assert.Throws<ArgumentException>(() => RuntimePackageInstaller.Remove(RuntimeBackend.Cpu, backend));
    }

    [Fact]
    public void Messages_AreSpecificAndActionable_ForEachDownloadFailure()
    {
        Assert.Contains("quarantine", DownloadDiagnostics.Describe(new IntegrityException("m", "a", "b", "q")));
        Assert.Contains("Confirm", DownloadDiagnostics.Describe(new ConsentRequiredException("m")));
        Assert.Contains("resume", DownloadDiagnostics.Describe(new OperationCanceledException()));
        Assert.Contains("connection", DownloadDiagnostics.Describe(new HttpRequestException("x")));
        Assert.Contains("free space", DownloadDiagnostics.Describe(new IOException("disk full")));
        Assert.Contains("Press Download", DownloadDiagnostics.Describe(new InvalidOperationException()));
        foreach (var ex in new Exception[] { new IntegrityException("m", "a", "b", "q"), new HttpRequestException("x") })
        {
            Assert.DoesNotContain("Ollama", DownloadDiagnostics.Describe(ex), StringComparison.OrdinalIgnoreCase);
        }
    }

    // ---- Graphics state: the plain-language content the settings page shows ----

    private static readonly GpuInfo Rtx3060 = new("NVIDIA GeForce RTX 3060", "NVIDIA", 12 * Gb, "617.14");

    private static BackendInputs Inputs(params RuntimeBackend[] installed) =>
        new(new[] { Rtx3060 }, true, new HashSet<RuntimeBackend>(installed), "auto", 2 * Gb);

    [Fact]
    public void Status_ShowsTheGpuVramAndDriver()
    {
        var inputs = Inputs(RuntimeBackend.Cuda);
        var status = GraphicsStatusBuilder.Build(inputs, BackendSelector.Choose(inputs), null, null, RuntimeState.Stopped, null);
        Assert.Equal("NVIDIA GeForce RTX 3060", status.Gpu);
        Assert.Equal("12.0 GB", status.Vram);
        Assert.Equal("617.14", status.Driver);
        Assert.True(status.CudaInstalled);
        Assert.Contains("CUDA", status.Runtimes);
    }

    [Fact]
    public void Status_WithNoGpu_SaysSo()
    {
        var inputs = new BackendInputs(Array.Empty<GpuInfo>(), false, new HashSet<RuntimeBackend>(), "auto", Gb);
        var status = GraphicsStatusBuilder.Build(inputs, BackendSelector.Choose(inputs), null, null, RuntimeState.Stopped, null);
        Assert.Equal("No GPU found", status.Gpu);
        Assert.Equal("Unknown", status.Vram);
        Assert.Equal("CPU only (no GPU runtime downloaded)", status.Runtimes);
    }

    [Fact]
    public void Status_ShowsTheFallbackAsAWarning()
    {
        var inputs = Inputs();
        var decision = BackendSelector.Choose(inputs);
        var status = GraphicsStatusBuilder.Build(inputs, decision, RuntimeBackend.Cpu,
            "The CUDA runtime is not installed, so the CPU is used.", RuntimeState.Ready, null);
        Assert.Equal("The CUDA runtime is not installed, so the CPU is used.", status.Warning);
        Assert.Contains("CPU is running the model now", status.Active);
    }

    [Fact]
    public void Status_ShowsACrashAsAWarning()
    {
        var inputs = Inputs(RuntimeBackend.Cuda);
        var status = GraphicsStatusBuilder.Build(inputs, BackendSelector.Choose(inputs), null, null,
            RuntimeState.Crashed, "The chat runtime stopped unexpectedly. Press Retry to restart it.");
        Assert.Contains("Press Retry", status.Warning);
    }

    [Fact]
    public void Status_HasNoWarning_WhenAllIsWell()
    {
        var inputs = Inputs(RuntimeBackend.Cuda);
        var status = GraphicsStatusBuilder.Build(inputs, BackendSelector.Choose(inputs), RuntimeBackend.Cuda, null,
            RuntimeState.Ready, null);
        Assert.Null(status.Warning);
        Assert.Equal("CUDA (NVIDIA GPU) is running the model now", status.Active);
    }
}
