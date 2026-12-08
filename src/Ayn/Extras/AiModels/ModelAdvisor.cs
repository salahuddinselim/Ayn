using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>How a model suits this PC. Shown as a label, with the consequences written out beside it.</summary>
public enum ModelFit
{
    /// <summary>The model Ayn suggests for this PC.</summary>
    Recommended,
    /// <summary>Lighter than needed: faster, with simpler answers.</summary>
    Smaller,
    /// <summary>Heavier than suggested, but it should run. Replies are slower and it uses more memory.</summary>
    Heavy,
    /// <summary>Too heavy for this PC. It may not load, or it will slow down Windows and other apps.</summary>
    NotAdvised,
}

/// <summary>The advice for one model on one PC: the label, the consequences, and a warning when there is one.</summary>
public sealed record ModelAdvice(LocalModel Model, ModelFit Fit, string Headline, IReadOnlyList<string> Consequences, string Warning)
{
    public bool IsRecommended => Fit == ModelFit.Recommended;
}

/// <summary>
/// Explains each chat model for this PC in plain words: the memory it needs, how fast it feels, what answers it gives,
/// and what happens if the user picks a heavier one. The user can always choose any model; this only tells them the cost.
/// Pure functions, so the rules are unit-tested without the hardware.
/// </summary>
public static class ModelAdvisor
{
    private const long OneGb = 1024L * 1024 * 1024;

    /// <summary>RAM in bytes that a model runs comfortably in, with Windows and Ayn running too.</summary>
    public static long ComfortableRamBytes(LocalModel model) => model.Id switch
    {
        "qwen2.5-0.5b" => 4 * OneGb,
        "gemma-3-1b" => 6 * OneGb,
        "qwen2.5-1.5b" => 8 * OneGb,
        "qwen2.5-3b" => 16 * OneGb,
        _ => Math.Max(4 * OneGb, model.ExpectedBytes * 4),
    };

    /// <summary>Advice for every chat model, smallest download first.</summary>
    public static IReadOnlyList<ModelAdvice> AdviseAll(HardwareInfo hw) =>
        AiModelCatalog.All.OrderBy(m => m.ExpectedBytes).Select(m => Advise(hw, m)).ToList();

    public static ModelAdvice Advise(HardwareInfo hw, LocalModel model)
    {
        var recommended = AiModelCatalog.Recommend(hw);
        long ram = hw.TotalRamBytes;
        long comfortable = ComfortableRamBytes(model);
        var warnings = new List<string>();

        ModelFit fit;
        if (model.Id == recommended.Id) fit = ModelFit.Recommended;
        else if (ram < comfortable * 3 / 4)
        {
            fit = ModelFit.NotAdvised;
            warnings.Add("This PC has " + Gb(ram) + " of memory. " + model.Name + " needs about " + Gb(comfortable) +
                         " to run well. It may fail to load, or it will slow down Windows and your other apps while it runs.");
        }
        else if (model.ExpectedBytes > recommended.ExpectedBytes)
        {
            fit = ModelFit.Heavy;
            warnings.Add("This is heavier than the one we suggest for this PC. Answers are better, but each reply takes longer and " +
                         "the model keeps more memory busy while Ayn is open.");
        }
        else fit = ModelFit.Smaller;

        // Drive space: the download is kept as a partial file while it runs, so about twice its size is needed.
        long free = hw.FreeDiskBytes;
        if (free > 0 && free < model.ExpectedBytes * 2)
            warnings.Add("Only " + Gb(free) + " is free on the drive where Ayn keeps its models. The download needs about " +
                         Gb(model.ExpectedBytes * 2) + " while it runs.");

        var headline = fit switch
        {
            ModelFit.Recommended => "Recommended for this PC",
            ModelFit.Smaller => "Works here, lighter than needed",
            ModelFit.Heavy => "Heavier than suggested",
            _ => "Too heavy for this PC",
        };

        var lines = new List<string>
        {
            "Download: " + Mb(model.ExpectedBytes) + ".",
            "Memory while it runs: about " + Gb(comfortable) + ".",
            Speed(model),
            Quality(model),
        };

        return new ModelAdvice(model, fit, headline, lines, warnings.Count == 0 ? null : string.Join(" ", warnings));
    }

    /// <summary>"8.0 GB RAM · NVIDIA GeForce RTX 3050 · 42 GB free on C:". Empty parts are left out.</summary>
    public static string Describe(HardwareInfo hw)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(hw.CpuName)) parts.Add(hw.CpuName.Trim());
        parts.Add(Gb(hw.TotalRamBytes) + " RAM");
        parts.Add(string.IsNullOrWhiteSpace(hw.GpuName) ? "no graphics card detected" : hw.GpuName.Trim());
        if (hw.FreeDiskBytes > 0) parts.Add(Gb(hw.FreeDiskBytes) + " free on the drive for models");
        return string.Join(" · ", parts);
    }

    /// <summary>
    /// For Bangla voice: the chat model that answers best in Bengali script. Small models often reply in English or
    /// Banglish, which the Bangla voice cannot speak.
    /// </summary>
    public static LocalModel BanglaChatModel => AiModelCatalog.Qwen3B;

    /// <summary>A hint to show when Bangla is the speech language and the chosen chat model is weak in Bengali. Null when it is fine.</summary>
    public static string BanglaChatHint(LocalModel chosen) =>
        chosen == null || chosen.Id == BanglaChatModel.Id
            ? null
            : "For Bangla replies, " + BanglaChatModel.Name + " answers in Bengali far more reliably than " + chosen.Name + ".";

    private static string Speed(LocalModel m) => m.Id switch
    {
        "qwen2.5-0.5b" => "Speed: fastest of the chat models. Replies come quickly on a CPU, even on older laptops.",
        "gemma-3-1b" => "Speed: fast. Replies come quickly on most laptops.",
        "qwen2.5-1.5b" => "Speed: moderate. Replies take longer than the smaller models.",
        "qwen2.5-3b" => "Speed: slow on a CPU. Longer replies can take a while, and it is the least suited to a laptop on battery.",
        _ => "Speed: depends on this PC.",
    };

    private static string Quality(LocalModel m) => m.Id switch
    {
        "qwen2.5-0.5b" => "Answers: short and simple. Bengali is weak.",
        "gemma-3-1b" => "Answers: short. Bengali has not been checked on this app.",
        "qwen2.5-1.5b" => "Answers: better and more varied, in more languages. Bengali is usable but not always correct.",
        "qwen2.5-3b" => "Answers: the best of the chat models here. Still limited by the short memory of one conversation.",
        _ => "Answers: depends on the model.",
    };

    private static string Gb(long bytes) => (bytes / (double)OneGb).ToString("0.#", CultureInfo.InvariantCulture) + " GB";

    private static string Mb(long bytes) => (bytes / 1048576.0).ToString("0", CultureInfo.InvariantCulture) + " MB";
}
