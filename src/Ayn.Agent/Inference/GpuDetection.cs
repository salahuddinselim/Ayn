using System.Diagnostics;
using System.Globalization;
using Microsoft.Win32;

namespace Ayn.Agent.Inference;

/// <summary>One graphics adapter as the app understands it.</summary>
/// <param name="VramBytes">Dedicated video memory in bytes. 0 when it could not be read.</param>
/// <param name="DriverVersion">NVIDIA driver version as nvidia-smi reports it (for example 617.14), or null.</param>
public sealed record GpuInfo(string Name, string Vendor, long VramBytes, string? DriverVersion);

/// <summary>Reads the GPUs in this PC. Video memory comes from exact sources, not from the 32-bit value WMI reports.</summary>
public static class GpuDetection
{
    private const string DisplayAdapterClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    public static string VendorOf(string name)
    {
        if (name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return "NVIDIA";
        if (name.Contains("AMD", StringComparison.OrdinalIgnoreCase) || name.Contains("Radeon", StringComparison.OrdinalIgnoreCase)) return "AMD";
        if (name.Contains("Intel", StringComparison.OrdinalIgnoreCase)) return "Intel";
        return "Other";
    }

    /// <summary>
    /// Parses one line of nvidia-smi output: "name, driver_version, memory.total" with memory in MiB and no units.
    /// Returns null for anything that does not parse.
    /// </summary>
    public static GpuInfo? ParseNvidiaSmiLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        var parts = line.Split(',').Select(p => p.Trim()).ToArray();
        if (parts.Length < 3) return null;
        if (!long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long mib)) return null;
        return new GpuInfo(parts[0], "NVIDIA", mib * 1024L * 1024L, parts[1]);
    }

    /// <summary>The 64-bit memory value the display driver stores in the registry, or 0 when it is absent or not usable.</summary>
    public static long VramFromRegistry(object? value)
    {
        return value switch
        {
            long l when l > 0 => l,
            byte[] bytes when bytes.Length >= 8 => (long)BitConverter.ToUInt64(bytes, 0),
            _ => 0,
        };
    }

    /// <summary>Every display adapter in the registry, with its driver-reported memory.</summary>
    public static List<GpuInfo> ReadRegistryAdapters()
    {
        var found = new List<GpuInfo>();
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(DisplayAdapterClass);
            if (root == null) return found;
            foreach (var index in root.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)))
            {
                using var key = root.OpenSubKey(index);
                var name = key?.GetValue("DriverDesc") as string;
                if (string.IsNullOrWhiteSpace(name)) continue;
                long vram = VramFromRegistry(key!.GetValue("HardwareInformation.qwMemorySize"));
                found.Add(new GpuInfo(name, VendorOf(name), vram, null));
            }
        }
        catch (Exception)
        {
            // Registry not readable: return what we have.
        }
        return found;
    }

    /// <summary>nvidia-smi for exact NVIDIA memory and driver version. Returns an empty list if it is missing or slow.</summary>
    public static List<GpuInfo> ReadNvidiaSmi()
    {
        var found = new List<GpuInfo>();
        try
        {
            var startInfo = new ProcessStartInfo("nvidia-smi", "--query-gpu=name,driver_version,memory.total --format=csv,noheader,nounits")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };
            using var process = Process.Start(startInfo);
            if (process == null) return found;
            string output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(3000)) { process.Kill(); return found; }
            if (process.ExitCode != 0) return found;
            foreach (var line in output.Split('\n'))
            {
                var gpu = ParseNvidiaSmiLine(line);
                if (gpu != null) found.Add(gpu);
            }
        }
        catch (Exception)
        {
            // nvidia-smi is not installed or cannot run. The registry values are used instead.
        }
        return found;
    }

    /// <summary>
    /// Every GPU: NVIDIA adapters use nvidia-smi's exact memory and driver version, and the rest use the registry value.
    /// An adapter listed in both places is counted once.
    /// </summary>
    public static List<GpuInfo> Detect()
    {
        var smi = ReadNvidiaSmi();
        var result = new List<GpuInfo>(smi);
        foreach (var adapter in ReadRegistryAdapters())
        {
            if (adapter.Vendor == "NVIDIA" && smi.Count > 0) continue;
            result.Add(adapter);
        }
        return result;
    }

    /// <summary>True when the Vulkan loader is installed, which is what Vulkan builds need to find a GPU.</summary>
    public static bool HasVulkanLoader() =>
        File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "vulkan-1.dll"));

    /// <summary>Parses an NVIDIA driver version such as "617.14" into a number for comparison. Returns null if it is not one.</summary>
    public static double? ParseDriver(string? version) =>
        double.TryParse(version, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : null;
}
