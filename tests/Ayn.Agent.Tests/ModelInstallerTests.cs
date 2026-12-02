using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using Ayn.Agent.Models;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>Consent, progress, resume, checksum rejection and quarantine, tested against a fake server that supports Range.</summary>
public class ModelInstallerTests : IDisposable
{
    private const string Url = "https://huggingface.co/test/repo/resolve/main/test-model.gguf";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ayn-models-test-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private static byte[] Payload(int size)
    {
        var bytes = new byte[size];
        new Random(7).NextBytes(bytes);
        return bytes;
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static ModelSpec SpecFor(byte[] payload, string? sha = null, string url = Url) =>
        new("test-model", "test-model.gguf", url, payload.Length, sha ?? Sha(payload));

    /// <summary>A fake Hugging Face: serves bytes, honours Range unless told not to, and can answer from another host.</summary>
    private sealed class FakeServer : HttpMessageHandler
    {
        public byte[] Body { get; set; } = Array.Empty<byte>();
        public bool HonourRange { get; set; } = true;
        public string? ResponseHost { get; set; }
        public int ShortBy { get; set; }
        public List<string?> RangesSeen { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            RangesSeen.Add(request.Headers.Range?.ToString());
            long from = 0;
            HttpResponseMessage response;
            if (HonourRange && request.Headers.Range is { Ranges.Count: > 0 } range && range.Ranges.First().From is long start)
            {
                from = start;
                var slice = Body.AsSpan((int)from).ToArray();
                response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(slice) };
            }
            else
            {
                response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Body) };
            }
            if (ShortBy > 0 && response.Content is ByteArrayContent)
            {
                var bytes = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                response.Content = new ByteArrayContent(bytes.AsSpan(0, bytes.Length - ShortBy).ToArray());
            }
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, ResponseHost == null ? request.RequestUri : new Uri("https://" + ResponseHost + "/file"));
            return Task.FromResult(response);
        }
    }

    private ModelInstaller Installer(FakeServer server) => new(_folder, server);

    [Fact]
    public async Task NoConsent_NoDownload()
    {
        var payload = Payload(1000);
        var server = new FakeServer { Body = payload };
        var installer = Installer(server);

        await Assert.ThrowsAsync<ConsentRequiredException>(() =>
            installer.DownloadAsync(SpecFor(payload), null, null, CancellationToken.None));
        Assert.Empty(server.RangesSeen);
        Assert.False(File.Exists(installer.FinalPath(SpecFor(payload))));
    }

    [Fact]
    public async Task ConsentForAnotherModel_IsNotEnough()
    {
        var payload = Payload(1000);
        var installer = Installer(new FakeServer { Body = payload });

        await Assert.ThrowsAsync<ConsentRequiredException>(() =>
            installer.DownloadAsync(SpecFor(payload), DownloadConsent.Given("some-other-model"), null, CancellationToken.None));
    }

    [Fact]
    public async Task WithConsent_DownloadsVerifiesAndInstalls_ReportingProgress()
    {
        var payload = Payload(300_000);
        var server = new FakeServer { Body = payload };
        var installer = Installer(server);
        var reports = new List<long>();

        var path = await installer.DownloadAsync(SpecFor(payload), DownloadConsent.Given("test-model"),
            new Progress<DownloadProgress>(p => reports.Add(p.Received)), CancellationToken.None);

        Assert.Equal(payload, File.ReadAllBytes(path));
        Assert.False(File.Exists(installer.PartialPath(SpecFor(payload))));
        Assert.True(reports.Count > 2, "Progress should be reported for each chunk.");
        Assert.Equal(payload.Length, reports[^1]);
        Assert.All(reports.Zip(reports.Skip(1)), pair => Assert.True(pair.Second >= pair.First));
    }

    [Fact]
    public async Task InterruptedDownload_ResumesFromThePartialFile()
    {
        var payload = Payload(200_000);
        var server = new FakeServer { Body = payload };
        var installer = Installer(server);
        var spec = SpecFor(payload);
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(installer.PartialPath(spec), payload.AsSpan(0, 80_000).ToArray());

        var path = await installer.DownloadAsync(spec, DownloadConsent.Given("test-model"), null, CancellationToken.None);

        Assert.Equal("bytes=80000-", server.RangesSeen[0]);
        Assert.Equal(payload, File.ReadAllBytes(path));
    }

    [Fact]
    public async Task ServerIgnoringRange_RestartsFromZero_AndStillVerifies()
    {
        var payload = Payload(120_000);
        var server = new FakeServer { Body = payload, HonourRange = false };
        var installer = Installer(server);
        var spec = SpecFor(payload);
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(installer.PartialPath(spec), new byte[5_000]);

        var path = await installer.DownloadAsync(spec, DownloadConsent.Given("test-model"), null, CancellationToken.None);

        Assert.Equal(payload, File.ReadAllBytes(path));
    }

    [Fact]
    public async Task ChecksumMismatch_IsRejected_AndQuarantined_NotInstalled()
    {
        var payload = Payload(50_000);
        var server = new FakeServer { Body = payload };
        var installer = Installer(server);
        var wrongSpec = SpecFor(payload, sha: new string('a', 64));

        var ex = await Assert.ThrowsAsync<IntegrityException>(() =>
            installer.DownloadAsync(wrongSpec, DownloadConsent.Given("test-model"), null, CancellationToken.None));

        Assert.False(File.Exists(installer.FinalPath(wrongSpec)), "A file that fails its checksum must not be installed.");
        Assert.False(File.Exists(installer.PartialPath(wrongSpec)));
        Assert.True(File.Exists(ex.QuarantinedPath), "The bad file is kept in quarantine.");
        Assert.StartsWith(installer.QuarantineFolder, ex.QuarantinedPath);
        Assert.Equal(Sha(payload), ex.ActualSha256);
    }

    [Fact]
    public async Task ShortDownload_KeepsThePartialFile_AndAsksToResume()
    {
        var payload = Payload(40_000);
        var server = new FakeServer { Body = payload, ShortBy = 1_000 };
        var installer = Installer(server);
        var spec = SpecFor(payload);

        await Assert.ThrowsAsync<ModelDownloadException>(() =>
            installer.DownloadAsync(spec, DownloadConsent.Given("test-model"), null, CancellationToken.None));

        Assert.True(File.Exists(installer.PartialPath(spec)));
        Assert.False(File.Exists(installer.FinalPath(spec)));
    }

    [Fact]
    public async Task RedirectToAnotherHost_IsRefused()
    {
        var payload = Payload(1_000);
        var server = new FakeServer { Body = payload, ResponseHost = "evil.example.com" };
        var installer = Installer(server);

        await Assert.ThrowsAsync<ModelDownloadException>(() =>
            installer.DownloadAsync(SpecFor(payload), DownloadConsent.Given("test-model"), null, CancellationToken.None));
        Assert.Empty(Directory.Exists(_folder) ? Directory.GetFiles(_folder, "*.gguf") : Array.Empty<string>());
    }

    [Fact]
    public async Task PauseByCancelling_KeepsTheBytesAlreadyWritten()
    {
        var payload = Payload(300_000);
        var server = new FakeServer { Body = payload };
        var installer = Installer(server);
        var spec = SpecFor(payload);
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            installer.DownloadAsync(spec, DownloadConsent.Given("test-model"),
                new Progress<DownloadProgress>(p => { if (p.Received > 0) cts.Cancel(); }), cts.Token));

        Assert.True(File.Exists(installer.PartialPath(spec)));
        Assert.True(new FileInfo(installer.PartialPath(spec)).Length > 0);
        Assert.False(File.Exists(installer.FinalPath(spec)));
    }

    [Fact]
    public void OnlyHttpsHuggingFaceAddresses_AreAllowed()
    {
        Assert.True(ModelInstaller.IsAllowedUrl("https://huggingface.co/x/y/resolve/main/a.gguf"));
        Assert.True(ModelInstaller.IsAllowedUrl("https://cdn-lfs.hf.co/a"));
        Assert.True(ModelInstaller.IsAllowedUrl("https://github.com/ggml-org/llama.cpp/releases/download/b1/a.zip"));
        Assert.True(ModelInstaller.IsAllowedUrl("https://objects.githubusercontent.com/a.zip"));
        Assert.False(ModelInstaller.IsAllowedUrl("https://github.com.evil.com/a.zip"));
        Assert.False(ModelInstaller.IsAllowedUrl("http://huggingface.co/x"));
        Assert.False(ModelInstaller.IsAllowedUrl("https://huggingface.co.evil.com/x"));
        Assert.False(ModelInstaller.IsAllowedUrl("https://example.com/a.gguf"));
        Assert.False(ModelInstaller.IsAllowedUrl("not a url"));
    }

    [Fact]
    public async Task VerifyInstalled_AcceptsGoodFile_AndQuarantinesBadOne()
    {
        var payload = Payload(10_000);
        var installer = Installer(new FakeServer());
        var spec = SpecFor(payload);
        Directory.CreateDirectory(_folder);

        File.WriteAllBytes(installer.FinalPath(spec), payload);
        Assert.True(await installer.VerifyInstalledAsync(spec, CancellationToken.None));

        File.WriteAllBytes(installer.FinalPath(spec), payload.Select(b => (byte)(b ^ 0xFF)).ToArray());
        Assert.False(await installer.VerifyInstalledAsync(spec, CancellationToken.None));
        Assert.False(File.Exists(installer.FinalPath(spec)));
        Assert.NotEmpty(Directory.GetFiles(installer.QuarantineFolder));
    }

    [Fact]
    public void Sha256Validation_RejectsMalformedValues()
    {
        Assert.True(ModelFiles.IsSha256Hex(new string('a', 64)));
        Assert.False(ModelFiles.IsSha256Hex(new string('a', 63)));
        Assert.False(ModelFiles.IsSha256Hex(new string('z', 64)));
        Assert.False(ModelFiles.IsSha256Hex(null));
    }

    // ---- Real download from Hugging Face: runs only when AYN_TEST_REAL_DOWNLOAD=1 (it fetches about 470 MB) ----

    [Fact]
    public async Task RealDownload_PausesResumes_AndMatchesThePinnedChecksum()
    {
        if (Environment.GetEnvironmentVariable("AYN_TEST_REAL_DOWNLOAD") != "1") return;
        var spec = new ModelSpec("qwen2.5-0.5b", "qwen2.5-0.5b-instruct-q4_k_m.gguf",
            "https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/resolve/main/qwen2.5-0.5b-instruct-q4_k_m.gguf",
            491_400_032L, "74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db");
        var installer = new ModelInstaller(_folder);
        using var cts = new CancellationTokenSource();

        // Pause after about 20 MB.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            installer.DownloadAsync(spec, DownloadConsent.Given(spec.Id),
                new Progress<DownloadProgress>(p => { if (p.Received > 20_000_000) cts.Cancel(); }), cts.Token));
        long partial = new FileInfo(installer.PartialPath(spec)).Length;
        Assert.True(partial > 20_000_000 && partial < spec.ExpectedBytes, "The pause should leave a partial file.");

        // Resume to the end. The checksum is checked over the whole file.
        var path = await installer.DownloadAsync(spec, DownloadConsent.Given(spec.Id), null, CancellationToken.None);
        Assert.Equal(spec.ExpectedBytes, new FileInfo(path).Length);
        Assert.Equal(spec.Sha256Hex, await ModelFiles.Sha256HexAsync(path, CancellationToken.None));
    }
}
