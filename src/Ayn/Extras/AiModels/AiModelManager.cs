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

/// <summary>A small local chat model that the app can download and run in-process (LLamaSharp, no Ollama).</summary>
public sealed record LocalModel(string Id, string Name, string FileName, string Url, long ApproxBytes, string Note);

public sealed record HardwareInfo(long TotalRamBytes, long? GpuRamBytes, string GpuName);

public static class AiModelCatalog
{
    /// <summary>Smallest useful Qwen model (about 470 MB). For CPU machines with 8 GB of RAM or less.</summary>
    public static readonly LocalModel Qwen05Tiny = new(
        "qwen2.5-0.5b", "Qwen2.5 0.5B (smallest, 8 GB RAM)", "qwen2.5-0.5b-instruct-q4_k_m.gguf",
        "https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/resolve/main/qwen2.5-0.5b-instruct-q4_k_m.gguf",
        469L * 1024 * 1024,
        "Smallest. Fast on a CPU with 8 GB RAM. Short, simpler answers; Bengali is weak.");

    public static readonly LocalModel Gemma1B = new(
        "gemma-3-1b", "Gemma 3 1B (lightest)", "gemma-3-1b-it-Q4_K_M.gguf",
        "https://huggingface.co/unsloth/gemma-3-1b-it-GGUF/resolve/main/gemma-3-1b-it-Q4_K_M.gguf",
        769L * 1024 * 1024,
        "Smallest option for machines with about 4 GB of free RAM. Shorter answers.");

    /// <summary>Light multilingual model that LLamaSharp 0.26 can load on this PC.</summary>
    public static readonly LocalModel Qwen25Small = new(
        "qwen2.5-1.5b", "Qwen2.5 1.5B (recommended)", "qwen2.5-1.5b-instruct-q4_k_m.gguf",
        "https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/resolve/main/qwen2.5-1.5b-instruct-q4_k_m.gguf",
        1_066L * 1024 * 1024,
        "Light, multilingual. Bengali quality needs checking.");

    public static IReadOnlyList<LocalModel> All { get; } = new[] { Qwen25Small, Qwen05Tiny, Gemma1B };

    public static string ModelsFolder => Path.Combine(AppPaths.DataDir, "models");

    public static string PathFor(LocalModel model) => Path.Combine(ModelsFolder, model.FileName);

    public static bool IsDownloaded(LocalModel model) => File.Exists(PathFor(model));

    /// <summary>Removes the model file from this PC. Returns false if it was not there.</summary>
    public static bool Delete(LocalModel model)
    {
        var path = PathFor(model);
        if (!File.Exists(path)) return false;
        File.Delete(path);
        return true;
    }

    /// <summary>
    /// Qwen2.5 0.5B for machines with under 8 GB of RAM, Qwen2.5 1.5B otherwise.
    /// The user can switch models in Settings.
    /// </summary>
    public static LocalModel Recommend(HardwareInfo hw) =>
        hw.TotalRamBytes < 8L * 1024 * 1024 * 1024 ? Qwen05Tiny : Qwen25Small;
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
        return new HardwareInfo(ram, gpuRam, gpuName);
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

public static class OllamaDetector
{
    /// <summary>True if an Ollama server answers on localhost. Ollama is optional; the app does not need it.</summary>
    public static async Task<bool> IsRunningAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
            using var resp = await http.GetAsync("http://localhost:11434/api/tags");
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>Downloads a model into the app's data folder. Resumes a partial file if one exists.</summary>
public static class ModelDownloader
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(30) };

    public static async Task DownloadAsync(LocalModel model, IProgress<double> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(AiModelCatalog.ModelsFolder);
        var target = AiModelCatalog.PathFor(model);
        var partial = target + ".part";
        long have = File.Exists(partial) ? new FileInfo(partial).Length : 0;

        using var req = new HttpRequestMessage(HttpMethod.Get, model.Url);
        if (have > 0) req.Headers.Range = new RangeHeaderValue(have, null);
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (have > 0 && resp.StatusCode != System.Net.HttpStatusCode.PartialContent)
        {
            // Server ignored the range; start again.
            have = 0;
        }
        resp.EnsureSuccessStatusCode();
        var total = (resp.Content.Headers.ContentLength ?? 0) + have;

        using (var src = await resp.Content.ReadAsStreamAsync(ct))
        using (var dst = new FileStream(partial, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write))
        {
            var buffer = new byte[1 << 16];
            long done = have;
            int n;
            while ((n = await src.ReadAsync(buffer.AsMemory(0, buffer.Length), ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                done += n;
                if (total > 0) progress?.Report((double)done / total);
            }
        }
        File.Move(partial, target, overwrite: true);
        progress?.Report(1.0);
    }
}
