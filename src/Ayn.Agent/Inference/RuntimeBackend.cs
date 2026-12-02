namespace Ayn.Agent.Inference;

/// <summary>Which llama.cpp build runs the model. CPU ships with Ayn. CUDA and Vulkan are downloaded with consent.</summary>
public enum RuntimeBackend
{
    Cpu,
    Cuda,
    Vulkan,
}

/// <summary>One downloadable runtime archive, pinned to its source and its SHA-256.</summary>
public sealed record RuntimePackage(string Id, string FileName, string Url, long ExpectedBytes, string Sha256Hex);

/// <summary>
/// The GPU runtime packages from llama.cpp release b12927. Each value and size comes from GitHub's release asset digest.
/// Only these exact files are downloaded.
/// </summary>
public static class RuntimePackages
{
    public const string Release = "b12927";

    public static readonly RuntimePackage CudaServer = new(
        "llama-cuda-12.4", "llama-b12927-bin-win-cuda-12.4-x64.zip",
        "https://github.com/ggml-org/llama.cpp/releases/download/b12927/llama-b12927-bin-win-cuda-12.4-x64.zip",
        375_370_886L,
        "bad5f0ebf0f6fd9001dc61514dc7136289e0542d2b64c9acae6c76720ba48c0a");

    /// <summary>CUDA runtime DLLs that the CUDA server build needs next to it.</summary>
    public static readonly RuntimePackage CudaRuntime = new(
        "cudart-cuda-12.4", "cudart-llama-bin-win-cuda-12.4-x64.zip",
        "https://github.com/ggml-org/llama.cpp/releases/download/b12927/cudart-llama-bin-win-cuda-12.4-x64.zip",
        391_443_627L,
        "8c79a9b226de4b3cacfd1f83d24f962d0773be79f1e7b75c6af4ded7e32ae1d6");

    public static readonly RuntimePackage VulkanServer = new(
        "llama-vulkan", "llama-b12927-bin-win-vulkan-x64.zip",
        "https://github.com/ggml-org/llama.cpp/releases/download/b12927/llama-b12927-bin-win-vulkan-x64.zip",
        38_095_546L,
        "c46118e5519f1b5f3718f6326cf3fb68bfc1b7e0dfd103ee70ace4a95f086ad8");

    /// <summary>The packages that must all be installed for a backend. CUDA needs both archives.</summary>
    public static IReadOnlyList<RuntimePackage> For(RuntimeBackend backend) => backend switch
    {
        RuntimeBackend.Cuda => new[] { CudaServer, CudaRuntime },
        RuntimeBackend.Vulkan => new[] { VulkanServer },
        _ => Array.Empty<RuntimePackage>(),
    };

    /// <summary>The minimum NVIDIA driver version that runs the CUDA 12.4 build.</summary>
    public const double MinimumCudaDriver = 527.41;
}
