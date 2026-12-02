using Ayn.Agent.Inference;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>The app's backend decision reads the real hardware and installed runtimes, and always gives a reason.</summary>
public class AppBackendDecisionTests
{
    [Fact]
    public void Decision_AlwaysHasAReasonAndAReport()
    {
        var decision = AppInference.Decide();
        Assert.False(string.IsNullOrWhiteSpace(decision.Reason));
        Assert.False(string.IsNullOrWhiteSpace(decision.Report));
    }

    [Fact]
    public void BackendFolders_AreDistinctPerBackend()
    {
        Assert.NotEqual(AppInference.BackendFolder(RuntimeBackend.Cuda), AppInference.BackendFolder(RuntimeBackend.Vulkan));
        Assert.NotEqual(AppInference.BackendFolder(RuntimeBackend.Cpu), AppInference.BackendFolder(RuntimeBackend.Cuda));
    }
}
