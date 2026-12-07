using System.Diagnostics;
using Ayn.Agent;
using Ayn.Agent.Inference;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>
/// Runtime manager behaviour. The first group needs no model and always runs. The second group runs the real
/// llama-server with a real GGUF file. It runs only when AYN_TEST_LLAMA_DIR and AYN_TEST_GGUF point at them, so a
/// machine without them still passes the suite.
/// </summary>
public class InferenceRuntimeTests
{
    private static string? LlamaDir => Environment.GetEnvironmentVariable("AYN_TEST_LLAMA_DIR");
    private static string? TestModel => Environment.GetEnvironmentVariable("AYN_TEST_GGUF");

    private static bool RealRuntimeAvailable =>
        !string.IsNullOrWhiteSpace(LlamaDir) && File.Exists(Path.Combine(LlamaDir, "llama-server.exe"))
        && !string.IsNullOrWhiteSpace(TestModel) && File.Exists(TestModel);

    private static readonly IReadOnlyList<AynMessage> Question = new[] { new AynMessage("user", "Say hello.") };

    [Fact]
    public void Arguments_AreOneValuePerArgument_AndBindLoopbackOnly()
    {
        var args = InferenceRuntimeManager.BuildArguments(@"C:\models\a b.gguf", 50123, 2048, 3).ToList();

        Assert.Equal(new[] { "-m", @"C:\models\a b.gguf" }, args.Take(2));
        Assert.Equal("127.0.0.1", args[args.IndexOf("--host") + 1]);
        Assert.Equal("50123", args[args.IndexOf("--port") + 1]);
        Assert.Equal("2048", args[args.IndexOf("-c") + 1]);
        Assert.Equal("3", args[args.IndexOf("-t") + 1]);
        Assert.Contains("--no-webui", args);
        Assert.DoesNotContain("0.0.0.0", args);
    }

    [Fact]
    public void Server_RequiresAPerRunApiKey()
    {
        using var a = new InferenceRuntimeManager(Path.GetTempPath());
        using var b = new InferenceRuntimeManager(Path.GetTempPath());
        Assert.Equal(64, a.ApiKey.Length);
        Assert.NotEqual(a.ApiKey, b.ApiKey);

        var args = InferenceRuntimeManager.BuildArguments("m.gguf", 50123, 2048, 3, apiKey: a.ApiKey).ToList();
        Assert.Equal(a.ApiKey, args[args.IndexOf("--api-key") + 1]);
    }

    [Fact]
    public void FreePort_IsAUsablePortNumber()
    {
        int port = InferenceRuntimeManager.ChooseFreePort();
        Assert.InRange(port, 1024, 65535);
    }

    [Fact]
    public async Task MissingRuntime_IsReportedAsRuntimeMissing_AndNothingStarts()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ayn-no-runtime-" + Guid.NewGuid().ToString("N"));
        using var runtime = new InferenceRuntimeManager(dir);
        var model = Path.Combine(dir, "m.gguf");

        Assert.Equal(RuntimeState.NotInstalled, runtime.State);
        var ex = await Assert.ThrowsAsync<InferenceException>(() => runtime.EnsureLoadedAsync(model, 2048, CancellationToken.None));
        Assert.Equal(InferenceErrorKind.RuntimeMissing, ex.Kind);
        Assert.Null(runtime.ProcessId);
    }

    [Fact]
    public void PathRules_AcceptAGgufInsideAllowedFolder_AndRejectTheRest()
    {
        var root = Path.Combine(Path.GetTempPath(), "ayn-models-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var good = Path.Combine(root, "ok.gguf");
        File.WriteAllText(good, "x");
        var rules = new ModelPathRules(new[] { root });

        Assert.Equal(Path.GetFullPath(good), rules.Validate(good));
        Assert.Equal(InferenceErrorKind.ModelMissing, Assert.Throws<InferenceException>(() => rules.Validate(null)).Kind);
        Assert.Equal(InferenceErrorKind.InvalidModel, Assert.Throws<InferenceException>(() => rules.Validate(Path.Combine(root, "x.exe"))).Kind);
        Assert.Equal(InferenceErrorKind.InvalidModel, Assert.Throws<InferenceException>(() => rules.Validate(@"C:\Windows\System32\evil.gguf")).Kind);
        Assert.Equal(InferenceErrorKind.ModelMissing, Assert.Throws<InferenceException>(() => rules.Validate(Path.Combine(root, "gone.gguf"))).Kind);
    }

    [Fact]
    public void PathRules_RejectAFolderThatOnlyStartsWithTheAllowedName()
    {
        var root = Path.Combine(Path.GetTempPath(), "ayn-models-" + Guid.NewGuid().ToString("N"));
        var sibling = root + "-evil";
        Directory.CreateDirectory(sibling);
        var file = Path.Combine(sibling, "m.gguf");
        File.WriteAllText(file, "x");
        var rules = new ModelPathRules(new[] { root });

        Assert.Equal(InferenceErrorKind.InvalidModel, Assert.Throws<InferenceException>(() => rules.Validate(file)).Kind);
    }

    [Theory]
    [InlineData(InferenceErrorKind.RuntimeMissing)]
    [InlineData(InferenceErrorKind.RuntimeCrashed)]
    [InlineData(InferenceErrorKind.ModelMissing)]
    [InlineData(InferenceErrorKind.InsufficientMemory)]
    [InlineData(InferenceErrorKind.ApiFailed)]
    public void EveryKnownFailure_HasAUsefulMessage_AndNoOllama(InferenceErrorKind kind)
    {
        var text = InferenceDiagnostics.Describe(new InferenceException(kind, "detail text"));
        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.DoesNotContain("Ollama", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ModelMissing_TellsTheUserWhereToGetTheModel()
    {
        var text = InferenceDiagnostics.Describe(new InferenceException(InferenceErrorKind.ModelMissing, "x"));
        Assert.Contains("AI Models", text);
    }

    // ---- Real runtime checks: run only when AYN_TEST_LLAMA_DIR and AYN_TEST_GGUF are set ----

    [Fact]
    public async Task RealRuntime_LoadsAModel_StreamsAReply_AndUnloadsCleanly()
    {
        if (!RealRuntimeAvailable) return;
        using var runtime = new InferenceRuntimeManager(LlamaDir!);
        var provider = new RuntimeInferenceProvider(runtime, () => TestModel, new ModelPathRules(new[] { Path.GetDirectoryName(TestModel!)! }), 2048);

        var reply = new System.Text.StringBuilder();
        await foreach (var piece in provider.StreamChatAsync(Question, new InferenceOptions(MaxTokens: 24), CancellationToken.None))
        {
            reply.Append(piece);
        }

        Assert.Equal(RuntimeState.Ready, runtime.State);
        Assert.False(string.IsNullOrWhiteSpace(reply.ToString()), "The model returned no text.");

        int? pid = runtime.ProcessId;
        Assert.NotNull(pid);
        await runtime.UnloadAsync();
        Assert.Equal(RuntimeState.Stopped, runtime.State);
        Assert.Null(runtime.ProcessId);
        Assert.False(ProcessExists(pid!.Value), "The runtime process was still running after unload.");
    }

    [Fact]
    public async Task RealRuntime_CrashIsContained_AndTheRuntimeRestarts()
    {
        if (!RealRuntimeAvailable) return;
        using var runtime = new InferenceRuntimeManager(LlamaDir!);
        var model = TestModel!;
        var rules = new ModelPathRules(new[] { Path.GetDirectoryName(model)! });
        await runtime.EnsureLoadedAsync(rules.Validate(model), 2048, CancellationToken.None);
        int pid = runtime.ProcessId!.Value;

        // Kill the runtime from outside, as a crash would. The test process is the app here, and it must survive.
        Process.GetProcessById(pid).Kill(entireProcessTree: true);
        await WaitForAsync(() => runtime.State == RuntimeState.Crashed, TimeSpan.FromSeconds(15));
        Assert.Equal(RuntimeState.Crashed, runtime.State);
        Assert.Contains("Ayn is still running", runtime.LastError);

        // Press Retry: the runtime starts again on the same model.
        await runtime.EnsureLoadedAsync(rules.Validate(model), 2048, CancellationToken.None);
        Assert.Equal(RuntimeState.Ready, runtime.State);
        Assert.NotEqual(pid, runtime.ProcessId);
        await runtime.UnloadAsync();
    }

    [Fact]
    public async Task RealRuntime_CorruptModel_FailsCleanly_WithoutCrashingTheApp()
    {
        if (!RealRuntimeAvailable) return;
        var dir = Path.Combine(Path.GetTempPath(), "ayn-corrupt-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var corrupt = Path.Combine(dir, "corrupt.gguf");
        File.WriteAllBytes(corrupt, new byte[4096]);
        using var runtime = new InferenceRuntimeManager(LlamaDir!);
        var rules = new ModelPathRules(new[] { dir });

        var ex = await Assert.ThrowsAsync<InferenceException>(() =>
            runtime.EnsureLoadedAsync(rules.Validate(corrupt), 2048, CancellationToken.None));

        Assert.True(ex.Kind is InferenceErrorKind.RuntimeCrashed or InferenceErrorKind.ModelLoading,
            "Expected a load failure, got " + ex.Kind);
        Assert.NotEqual(RuntimeState.Ready, runtime.State);
        Assert.Null(runtime.ProcessId);
    }

    [Fact]
    public async Task RealRuntime_SwitchingModels_UnloadsTheOldOne()
    {
        if (!RealRuntimeAvailable) return;
        var dir = Path.Combine(Path.GetTempPath(), "ayn-switch-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var copy = Path.Combine(dir, "second.gguf");
        File.Copy(TestModel!, copy);
        using var runtime = new InferenceRuntimeManager(LlamaDir!);
        var rules = new ModelPathRules(new[] { Path.GetDirectoryName(TestModel!)!, dir });

        await runtime.EnsureLoadedAsync(rules.Validate(TestModel), 2048, CancellationToken.None);
        int first = runtime.ProcessId!.Value;
        await runtime.EnsureLoadedAsync(rules.Validate(copy), 2048, CancellationToken.None);

        Assert.Equal(copy, runtime.LoadedModelPath, StringComparer.OrdinalIgnoreCase);
        Assert.False(ProcessExists(first), "The previous model's runtime was still running after the switch.");
        await runtime.UnloadAsync();
    }

    private static bool ProcessExists(int pid)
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

    private static async Task WaitForAsync(Func<bool> condition, TimeSpan limit)
    {
        var deadline = DateTime.UtcNow + limit;
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100);
        }
    }
}
