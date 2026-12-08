using Ayn.Agent.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using WindowsBuddy.Services;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// A model in the built-in catalogue. <see cref="ExpectedBytes"/> and <see cref="Sha256Hex"/> come from the model's source
/// (Hugging Face file metadata). A download is accepted only when both match.
/// </summary>
public sealed record LocalModel(string Id, string Name, string FileName, string Url, long ExpectedBytes, string Sha256Hex, string Tier, string Note)
{
    public ModelSpec ToSpec() => new(Id, FileName, Url, ExpectedBytes, Sha256Hex);
}

public sealed record HardwareInfo(long TotalRamBytes, long? GpuRamBytes, string GpuName, string CpuName = "", long FreeDiskBytes = 0);

public static class AiModelCatalog
{
    /// <summary>Smallest model. For CPU machines with 8 GB of RAM or less.</summary>
    public static readonly LocalModel Qwen05Tiny = new(
        "qwen2.5-0.5b", "Qwen2.5 0.5B (smallest)", "qwen2.5-0.5b-instruct-q4_k_m.gguf",
        "https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/resolve/main/qwen2.5-0.5b-instruct-q4_k_m.gguf",
        491_400_032L,
        "74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db",
        "CPU, 8 GB RAM",
        "Smallest. Fast on a CPU. Short, simpler answers; Bengali is weak.");

    public static readonly LocalModel Gemma1B = new(
        "gemma-3-1b", "Gemma 3 1B (lightest)", "gemma-3-1b-it-Q4_K_M.gguf",
        "https://huggingface.co/unsloth/gemma-3-1b-it-GGUF/resolve/main/gemma-3-1b-it-Q4_K_M.gguf",
        806_058_272L,
        "8270790f3ab69fdfe860b7b64008d9a19986d8df7e407bb018184caa08798ebd",
        "CPU, 8 GB RAM",
        "Light alternative. Shorter answers.");

    /// <summary>Balanced model for 8 to 16 GB of RAM.</summary>
    public static readonly LocalModel Qwen25Small = new(
        "qwen2.5-1.5b", "Qwen2.5 1.5B (recommended)", "qwen2.5-1.5b-instruct-q4_k_m.gguf",
        "https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/resolve/main/qwen2.5-1.5b-instruct-q4_k_m.gguf",
        1_117_320_736L,
        "6a1a2eb6d15622bf3c96857206351ba97e1af16c30d7a74ee38970e434e9407e",
        "CPU, 8 to 16 GB RAM",
        "Light, multilingual. Bengali quality needs checking.");

    /// <summary>More capable model for 16 GB of RAM. Slower on a CPU.</summary>
    public static readonly LocalModel Qwen3B = new(
        "qwen2.5-3b", "Qwen2.5 3B (more capable)", "qwen2.5-3b-instruct-q4_k_m.gguf",
        "https://huggingface.co/Qwen/Qwen2.5-3B-Instruct-GGUF/resolve/main/qwen2.5-3b-instruct-q4_k_m.gguf",
        2_104_932_768L,
        "626b4a6678b86442240e33df819e00132d3ba7dddfe1cdc4fbb18e0a9615c62d",
        "CPU, 16 GB RAM",
        "Better answers. Slower on a CPU; needs about 3 GB of free memory.");

    /// <summary>Chat models only. The speech model is in <see cref="Everything"/>.</summary>
    public static IReadOnlyList<LocalModel> All { get; } = new[] { Qwen25Small, Qwen05Tiny, Gemma1B, Qwen3B };

    /// <summary>Every model the app knows about: the chat models and the speech model.</summary>
    public static IReadOnlyList<LocalModel> Everything { get; } = new[] { Qwen25Small, Qwen05Tiny, Gemma1B, Qwen3B, SpeechCatalog.WhisperTiny, SpeechCatalog.WhisperBanglaLarge, SpeechCatalog.KokoroVoice, SpeechCatalog.BanglaVoice };

    public static string ModelsFolder => Path.Combine(AppPaths.DataDir, "models");

    public static string PathFor(LocalModel model) => Path.Combine(ModelsFolder, model.FileName);

    /// <summary>True only when the file is present at its expected size. Run <see cref="ModelInstaller.VerifyInstalledAsync"/> for the checksum.</summary>
    public static bool IsDownloaded(LocalModel model)
    {
        var path = PathFor(model);
        return File.Exists(path) && new FileInfo(path).Length == model.ExpectedBytes;
    }

    /// <summary>Removes the model file from this PC. Returns false if it was not there.</summary>
    public static bool Delete(LocalModel model)
    {
        var path = PathFor(model);
        if (!File.Exists(path)) return false;
        File.Delete(path);
        return true;
    }

    /// <summary>Under 8 GB of RAM: the smallest model. 8 to 16 GB: the balanced model. 16 GB or more: the capable model.</summary>
    public static LocalModel Recommend(HardwareInfo hw)
    {
        const long Gb = 1024L * 1024 * 1024;
        // Windows reports a little less memory than is installed (16 GB shows as about 15.6 GB), so the tiers
        // are set a little below their names. Otherwise a 16 GB laptop would be treated as an 8 GB one.
        if (hw.TotalRamBytes < (long)(7.5 * Gb)) return Qwen05Tiny;
        if (hw.TotalRamBytes < (long)(15.0 * Gb)) return Qwen25Small;
        return Qwen3B;
    }
}

public static class HardwareDetector
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    public static HardwareInfo Detect()
    {
        var mem = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        long ram = GlobalMemoryStatusEx(ref mem) ? (long)mem.TotalPhys : 0;
        var (gpuName, gpuRam) = ReadGpu();
        return new HardwareInfo(ram, gpuRam, gpuName, ReadCpu(), ReadFreeDisk());
    }

    /// <summary>The processor name from WMI, for example "Intel(R) Core(TM) i5-1135G7". Empty when it cannot be read.</summary>
    private static string ReadCpu()
    {
        try
        {
            using var searcher = new System.Management.ManagementObjectSearcher("SELECT Name FROM Win32_Processor");
            foreach (System.Management.ManagementObject cpu in searcher.Get())
            {
                return cpu["Name"]?.ToString()?.Trim() ?? "";
            }
        }
        catch
        {
        }
        return "";
    }

    /// <summary>Free space on the drive where Ayn keeps its models. Zero when it cannot be read.</summary>
    private static long ReadFreeDisk()
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(AiModelCatalog.ModelsFolder));
            return string.IsNullOrEmpty(root) ? 0 : new DriveInfo(root).AvailableFreeSpace;
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>
    /// Dedicated GPU memory from WMI. Windows stores AdapterRAM as 32 bits, so values above 4 GB are capped.
    /// Treat the result as a hint.
    /// </summary>
    private static (string Name, long? Ram) ReadGpu()
    {
        try
        {
            using var searcher = new System.Management.ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController");
            foreach (System.Management.ManagementObject gpu in searcher.Get())
            {
                var name = gpu["Name"]?.ToString();
                var ram = gpu["AdapterRAM"] is object v ? Convert.ToInt64(v) : (long?)null;
                return (name, ram);
            }
        }
        catch
        {
        }
        return (null, null);
    }
}

