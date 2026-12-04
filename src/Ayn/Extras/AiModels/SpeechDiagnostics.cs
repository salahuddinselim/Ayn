using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// Pure helpers for speech recognition: describes the captured audio so an empty result can be explained in
/// voice.log, and orders the Windows recognizers to try (the UI language first, then Bangla, then the rest).
/// </summary>
public static class SpeechDiagnostics
{
    /// <summary>Peak level below this (0 to 1) is treated as silence: usually a muted or wrong microphone.</summary>
    public const double SilentPeak = 0.01;

    public const int SampleRate = 16000;

    /// <summary>Length in seconds, peak and RMS level of 16 kHz mono 16-bit PCM.</summary>
    public static (double Seconds, double Peak, double Rms) Measure(byte[] pcm16Mono16k)
    {
        if (pcm16Mono16k is null || pcm16Mono16k.Length < 2) return (0, 0, 0);
        int count = pcm16Mono16k.Length / 2;
        double peak = 0, sumSquares = 0;
        for (int i = 0; i < count; i++)
        {
            double v = BitConverter.ToInt16(pcm16Mono16k, i * 2) / 32768.0;
            double a = Math.Abs(v);
            if (a > peak) peak = a;
            sumSquares += v * v;
        }
        return (count / (double)SampleRate, peak, Math.Sqrt(sumSquares / count));
    }

    /// <summary>A one-line description for voice.log, with a hint when the audio was silent.</summary>
    public static string Describe(byte[] pcm16Mono16k)
    {
        var (seconds, peak, rms) = Measure(pcm16Mono16k);
        var text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} s of audio, peak {1:0.000}, level {2:0.0000}", seconds, peak, rms);
        return peak < SilentPeak
            ? text + " (silent: the microphone may be muted or the wrong input device is selected)"
            : text;
    }

    /// <summary>
    /// The culture codes to try, in order, given the UI culture and the installed recognizers. The UI language comes
    /// first, then Bangla (so Bengali speech is tried even when Windows runs in English), then any others.
    /// </summary>
    public static IReadOnlyList<string> RecognizerOrder(string uiCulture, IEnumerable<string> installed)
    {
        var all = (installed ?? Array.Empty<string>()).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var ordered = new List<string>();
        void Add(Func<string, bool> pick)
        {
            foreach (var c in all)
            {
                if (pick(c) && !ordered.Contains(c, StringComparer.OrdinalIgnoreCase)) ordered.Add(c);
            }
        }

        var ui = uiCulture ?? "";
        var uiLang = ui.Split('-')[0];
        Add(c => string.Equals(c, ui, StringComparison.OrdinalIgnoreCase));
        Add(c => string.Equals(c.Split('-')[0], uiLang, StringComparison.OrdinalIgnoreCase));
        Add(c => string.Equals(c.Split('-')[0], "bn", StringComparison.OrdinalIgnoreCase));
        Add(_ => true);
        return ordered;
    }
}
