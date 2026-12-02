using System;
using System.IO;
using System.Media;
using System.Threading.Tasks;

namespace WindowsBuddy.BuddyCapsule.Activity;

public enum AlertChime
{
    /// <summary>Calm two-tone (C5 then E5) for prayer time.</summary>
    Salat,

    /// <summary>Soft single pulse for a break or meal.</summary>
    Break,

    /// <summary>Crisp short ping for mail and calendar.</summary>
    Ping,
}

/// <summary>
/// Synthesized chimes, built in code so no audio file can go missing. Output is 16-bit mono PCM WAV,
/// played with <see cref="SoundPlayer"/>.
/// </summary>
public static class AlertChimes
{
    public const int SampleRate = 22050;

    /// <summary>Set by Settings. When it returns true, no chime plays.</summary>
    public static Func<bool> IsMuted = () => !WindowsBuddy.Tools.ToolRegistry.Instance.NotificationSounds;

    public static AlertChime? ChimeFor(ActivityType type)
    {
        switch (type)
        {
            case ActivityType.SalatReminder:
                return AlertChime.Salat;
            case ActivityType.BreakReminder:
                return AlertChime.Break;
            case ActivityType.MailAlert:
            case ActivityType.CalendarAlert:
                return AlertChime.Ping;
            default:
                return null;
        }
    }

    public static byte[] BuildWav(AlertChime chime) => WrapPcm16Mono(Synthesize(chime), SampleRate);

    /// <summary>Plays the chime on a background thread. Never throws to the caller.</summary>
    public static void Play(AlertChime chime)
    {
        if (IsMuted()) return;
        Task.Run(() =>
        {
            try
            {
                var wav = BuildWav(chime);
                using var stream = new MemoryStream(wav);
                using var player = new SoundPlayer(stream);
                player.PlaySync();
            }
            catch (Exception ex)
            {
                WindowsBuddy.Core.TransactionLogger.Warn("[Chime] " + ex.Message);
            }
        });
    }

    public static short[] Synthesize(AlertChime chime)
    {
        switch (chime)
        {
            case AlertChime.Salat:
                return Mix(
                    (523.25, 0.00, 0.85, 0.42, 2.6),
                    (659.25, 0.28, 0.62, 0.36, 3.2));
            case AlertChime.Break:
                return Mix((440.0, 0.00, 0.45, 0.40, 6.0));
            case AlertChime.Ping:
                return Mix(
                    (1318.5, 0.00, 0.30, 0.34, 11.0),
                    (2637.0, 0.00, 0.12, 0.10, 16.0));
            default:
                throw new ArgumentOutOfRangeException(nameof(chime));
        }
    }

    /// <summary>
    /// One tone is (frequency Hz, start s, length s, amplitude 0..1, decay per second). Each tone has a 15 ms
    /// attack and an exponential decay so it does not click.
    /// </summary>
    private static short[] Mix(params (double Hz, double Start, double Length, double Amp, double Decay)[] tones)
    {
        double total = 0;
        foreach (var t in tones) total = Math.Max(total, t.Start + t.Length);
        int count = (int)Math.Ceiling(total * SampleRate);
        var buffer = new double[count];
        foreach (var t in tones)
        {
            int from = (int)(t.Start * SampleRate);
            int len = (int)(t.Length * SampleRate);
            for (int i = 0; i < len && from + i < count; i++)
            {
                double time = (double)i / SampleRate;
                double attack = Math.Min(1.0, time / 0.015);
                double envelope = attack * Math.Exp(-t.Decay * time);
                buffer[from + i] += t.Amp * envelope * Math.Sin(2 * Math.PI * t.Hz * time);
            }
        }
        var pcm = new short[count];
        for (int i = 0; i < count; i++)
        {
            double v = Math.Max(-1.0, Math.Min(1.0, buffer[i] * 0.9));
            pcm[i] = (short)Math.Round(v * short.MaxValue);
        }
        return pcm;
    }

    /// <summary>Wraps 16-bit mono samples in a RIFF/WAVE header (PCM, format tag 1).</summary>
    public static byte[] WrapPcm16Mono(short[] samples, int sampleRate)
    {
        int dataBytes = samples.Length * 2;
        using var ms = new MemoryStream(44 + dataBytes);
        using var w = new BinaryWriter(ms);
        w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + dataBytes);
        w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        w.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(sampleRate);
        w.Write(sampleRate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        w.Write(dataBytes);
        foreach (var s in samples) w.Write(s);
        w.Flush();
        return ms.ToArray();
    }
}
