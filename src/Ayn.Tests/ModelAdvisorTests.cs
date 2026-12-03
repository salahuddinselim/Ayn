using System.Linq;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>What each chat model means on a given PC: the label, the warning, and the drive-space check.</summary>
public class ModelAdvisorTests
{
    private const long Gb = 1024L * 1024 * 1024;

    private static HardwareInfo Pc(long ramGb, long freeDiskGb = 200) =>
        new(ramGb * Gb, null, "NVIDIA GeForce RTX 3050", "Intel(R) Core(TM) i5-1135G7", freeDiskGb * Gb);

    [Fact]
    public void ExactlyOneModelIsRecommended_AndItIsTheOneRecommendFor()
    {
        foreach (var ramGb in new long[] { 4, 7, 8, 12, 16, 32 })
        {
            var hw = Pc(ramGb);
            var advice = ModelAdvisor.AdviseAll(hw);
            Assert.Single(advice, a => a.IsRecommended);
            Assert.Equal(AiModelCatalog.Recommend(hw).Id, advice.Single(a => a.IsRecommended).Model.Id);
        }
    }

    [Fact]
    public void FourGbPc_WarnsAgainstTheBalancedModel()
    {
        var advice = ModelAdvisor.Advise(Pc(4), AiModelCatalog.Qwen25Small);

        Assert.Equal(ModelFit.NotAdvised, advice.Fit);
        Assert.Contains("This PC has 4 GB of memory", advice.Warning);
        Assert.Contains("needs about 8 GB", advice.Warning);
    }

    [Fact]
    public void EightGbPc_WarnsAgainstTheCapableModel_AndAcceptsTheLighterOnes()
    {
        var hw = Pc(8);

        Assert.Equal(ModelFit.Recommended, ModelAdvisor.Advise(hw, AiModelCatalog.Qwen25Small).Fit);
        Assert.Equal(ModelFit.NotAdvised, ModelAdvisor.Advise(hw, AiModelCatalog.Qwen3B).Fit);
        Assert.NotNull(ModelAdvisor.Advise(hw, AiModelCatalog.Qwen3B).Warning);
        Assert.Equal(ModelFit.Smaller, ModelAdvisor.Advise(hw, AiModelCatalog.Qwen05Tiny).Fit);
        Assert.Null(ModelAdvisor.Advise(hw, AiModelCatalog.Qwen05Tiny).Warning);
        Assert.Equal(ModelFit.Smaller, ModelAdvisor.Advise(hw, AiModelCatalog.Gemma1B).Fit);
    }

    [Fact]
    public void SevenGbPc_GetsTheSmallestModelAsRecommended_AndAWarningForTheBalancedOne()
    {
        var hw = Pc(7);

        Assert.True(ModelAdvisor.Advise(hw, AiModelCatalog.Qwen05Tiny).IsRecommended);
        var heavy = ModelAdvisor.Advise(hw, AiModelCatalog.Qwen25Small);
        Assert.Equal(ModelFit.Heavy, heavy.Fit);
        Assert.Contains("heavier than the one we suggest", heavy.Warning);
    }

    [Fact]
    public void SixteenGbPc_GetsTheCapableModel_AndTheBalancedOneIsLighter()
    {
        var hw = Pc(16);

        Assert.True(ModelAdvisor.Advise(hw, AiModelCatalog.Qwen3B).IsRecommended);
        var lighter = ModelAdvisor.Advise(hw, AiModelCatalog.Qwen25Small);
        Assert.Equal(ModelFit.Smaller, lighter.Fit);
        Assert.Null(lighter.Warning);
    }

    [Fact]
    public void LowDiskSpace_WarnsEvenForASmallModel()
    {
        // The 0.5B model needs about 1 GB free while it downloads, so 300 MB is too little.
        var hw = new HardwareInfo(8 * Gb, null, "x", "cpu", 300L * 1048576);

        var advice = ModelAdvisor.Advise(hw, AiModelCatalog.Qwen05Tiny);

        Assert.Contains("free on the drive where Ayn keeps its models", advice.Warning);
    }

    [Fact]
    public void Consequences_SayWhatTheDownloadCostsAndHowItFeels()
    {
        var advice = ModelAdvisor.Advise(Pc(8), AiModelCatalog.Qwen25Small);

        Assert.Contains(advice.Consequences, l => l.StartsWith("Download:"));
        Assert.Contains(advice.Consequences, l => l.StartsWith("Memory while it runs:"));
        Assert.Contains(advice.Consequences, l => l.StartsWith("Speed:"));
        Assert.Contains(advice.Consequences, l => l.StartsWith("Answers:"));
    }

    [Fact]
    public void Describe_ListsCpuMemoryGpuAndDisk_AndNotesAMissingGpu()
    {
        var text = ModelAdvisor.Describe(Pc(8, freeDiskGb: 42));

        Assert.Equal("Intel(R) Core(TM) i5-1135G7 · 8 GB RAM · NVIDIA GeForce RTX 3050 · 42 GB free on the drive for models", text);
        Assert.Contains("no graphics card detected", ModelAdvisor.Describe(new HardwareInfo(8 * Gb, null, null, "", 0)));
    }
}
