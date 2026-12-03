using System;
using System.Linq;
using System.Threading.Tasks;
using Ayn.Agent.Models;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>The built-in catalogue: every entry has a source, an exact size and a pinned checksum, and nothing downloads without consent.</summary>
public class AiModelCatalogTests
{
    private const long Gb = 1024L * 1024 * 1024;

    [Fact]
    public void EveryEntry_HasAnApprovedHttpsSource()
    {
        foreach (var model in AiModelCatalog.Everything)
        {
            Assert.True(ModelInstaller.IsAllowedUrl(model.Url), model.Id + " has an unapproved download address.");
        }
    }

    [Fact]
    public void EveryEntry_HasAValidPinnedSha256()
    {
        foreach (var model in AiModelCatalog.Everything)
        {
            Assert.True(ModelFiles.IsSha256Hex(model.Sha256Hex), model.Id + " has no valid SHA-256.");
            Assert.Equal(model.Sha256Hex.ToLowerInvariant(), model.Sha256Hex);
        }
    }

    [Fact]
    public void EveryEntry_HasAnExactExpectedSize()
    {
        foreach (var model in AiModelCatalog.Everything)
        {
            Assert.True(model.ExpectedBytes > 1_000_000, model.Id + " has no expected size.");
        }
    }

    [Fact]
    public void IdsAndFileNames_AreUnique()
    {
        var all = AiModelCatalog.Everything;
        Assert.Equal(all.Count, all.Select(m => m.Id).Distinct().Count());
        Assert.Equal(all.Count, all.Select(m => m.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void EveryChatModel_IsAGgufFile()
    {
        foreach (var model in AiModelCatalog.All)
        {
            Assert.EndsWith(".gguf", model.FileName, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void ToSpec_CarriesTheSameSourceSizeAndChecksum()
    {
        var model = AiModelCatalog.Qwen05Tiny;
        var spec = model.ToSpec();
        Assert.Equal(model.Id, spec.Id);
        Assert.Equal(model.FileName, spec.FileName);
        Assert.Equal(model.Url, spec.Url);
        Assert.Equal(model.ExpectedBytes, spec.ExpectedBytes);
        Assert.Equal(model.Sha256Hex, spec.Sha256Hex);
    }

    [Fact]
    public void Recommendation_UsesTheMemoryWindowsReports()
    {
        // Windows shows 8 GB machines as about 7.8 GB and 16 GB machines as about 15.6 GB.
        long Reported(double gb) => (long)(gb * Gb);
        Assert.Equal(AiModelCatalog.Qwen25Small, AiModelCatalog.Recommend(new HardwareInfo(Reported(7.8), null, "x")));
        Assert.Equal(AiModelCatalog.Qwen3B, AiModelCatalog.Recommend(new HardwareInfo(Reported(15.6), null, "x")));
    }

    [Fact]
    public void Recommendation_FollowsRamTiers()
    {
        Assert.Equal(AiModelCatalog.Qwen05Tiny, AiModelCatalog.Recommend(new HardwareInfo(4 * Gb, null, "x")));
        Assert.Equal(AiModelCatalog.Qwen25Small, AiModelCatalog.Recommend(new HardwareInfo(12 * Gb, null, "x")));
        Assert.Equal(AiModelCatalog.Qwen3B, AiModelCatalog.Recommend(new HardwareInfo(32 * Gb, null, "x")));
    }

    [Fact]
    public async Task StartingADownload_WithoutMatchingConsent_NeverStarts()
    {
        var model = AiModelCatalog.Qwen05Tiny;

        await Assert.ThrowsAsync<ConsentRequiredException>(() =>
            ModelDownloads.StartAsync(model, DownloadConsent.Given("a-different-model")));
        Assert.False(ModelDownloads.IsRunning(model));
    }

    [Fact]
    public void TheSpeechModel_IsPinnedToo()
    {
        var speech = SpeechCatalog.WhisperTiny;
        Assert.Equal("be07e048e1e599ad46341c8d2a135645097a538221678b7acdd1b1919c6e1b21", speech.Sha256Hex);
        Assert.Equal(77_691_713L, speech.ExpectedBytes);
        Assert.True(ModelInstaller.IsAllowedUrl(speech.Url));
    }
}
