using System.IO;
using WindowsBuddy.Extras.AiModels;
using WindowsBuddy.Services;
using Xunit;

namespace Ayn.Tests;

public class SpeechModelCatalogTests
{
    [Fact]
    public void WhisperTiny_IsInCatalog_AndResolvesToDataDirModels()
    {
        Assert.Contains(SpeechCatalog.WhisperTiny, AiModelCatalog.Everything);
        var expected = Path.Combine(AppPaths.DataDir, "models", "ggml-tiny.bin");
        Assert.Equal(expected, AiModelCatalog.PathFor(SpeechCatalog.WhisperTiny));
    }

    [Fact]
    public void WhisperTiny_IsNotOfferedAsAChatModel()
    {
        Assert.DoesNotContain(SpeechCatalog.WhisperTiny, AiModelCatalog.All);
    }
}
