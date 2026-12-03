using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NAudio.Wave;
using Ayn.Agent.Models;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Opt-in intelligibility check for the Bangla voice. Set AYN_BANGLA_SMOKE=1, AYN_BANGLA_WAV_DIR to a folder of
/// 24 kHz mono WAV files and AYN_BANGLA_SMOKE_OUT to a result file. Each WAV is resampled to 16 kHz and
/// transcribed with the app's own Whisper pipeline (Transcriber). Skipped otherwise.
/// </summary>
public class BanglaRoundTripSmokeTests
{
    [Fact]
    public async Task BanglaWavFiles_TranscribeBackWithWhisper()
    {
        if (Environment.GetEnvironmentVariable("AYN_BANGLA_SMOKE") != "1") return;
        var dir = Environment.GetEnvironmentVariable("AYN_BANGLA_WAV_DIR") ?? throw new InvalidOperationException("AYN_BANGLA_WAV_DIR is not set.");
        var outPath = Environment.GetEnvironmentVariable("AYN_BANGLA_SMOKE_OUT") ?? Path.Combine(Path.GetTempPath(), "ayn-bangla-roundtrip.txt");

        var lines = new List<string>();
        using var transcriber = new Transcriber();
        await transcriber.LoadAsync();
        foreach (var file in Directory.GetFiles(dir, "*.wav").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var pcm16k = ResampleTo16kPcm(file);
            var text = await transcriber.TranscribeAsync(pcm16k);
            lines.Add(Path.GetFileName(file) + " => " + text);
        }
        File.WriteAllLines(outPath, lines);
    }

    private static readonly string[] SynthSentences =
    {
        "আমি ভালো আছি, আপনাকে ধন্যবাদ।",
        "আজকের আবহাওয়া কেমন থাকবে?",
        "আমার পরের নামাজ কখন?",
        "নমস্কার, আপনি কেমন আছেন?",
        "আপনার ইমেইল পড়া হয়েছে।",
        "আমার order কোথায়?",
        "আজ একটা মিটিং আছে, দুপুর দুইটায়।",
    };

    /// <summary>
    /// Opt-in: set AYN_BANGLA_SYNTH_DIR to a folder. Synthesizes the sentences with the C# Bangla voice (both
    /// voices) into WAV files there. With AYN_BANGLA_DOWNLOAD=1 it first downloads the model through the same
    /// downloader and consent object the dialog uses, if the model is not already on this PC.
    /// </summary>
    [Fact]
    public async Task CSharpBanglaVoice_SynthesizesWavFiles()
    {
        var dir = Environment.GetEnvironmentVariable("AYN_BANGLA_SYNTH_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);

        var model = SpeechCatalog.BanglaVoice;
        if (!AiModelCatalog.IsDownloaded(model) && Environment.GetEnvironmentVariable("AYN_BANGLA_DOWNLOAD") == "1")
        {
            await ModelDownloads.StartAsync(model, DownloadConsent.Given(model.Id));
        }
        Assert.True(AiModelCatalog.IsDownloaded(model), "The Bangla model is not downloaded.");
        Assert.True(BanglaVoice.RuntimeFilesPresent, "The Bangla voice files are missing from the test output.");

        int index = 0;
        foreach (var voice in BanglaVoice.Speakers)
        {
            foreach (var sentence in SynthSentences)
            {
                index++;
                var samples = await BanglaVoice.Shared.SynthesizeAsync(sentence, voice);
                using var writer = new WaveFileWriter(Path.Combine(dir, "cs-" + voice + "-" + index + ".wav"), new WaveFormat(BanglaVoice.SampleRate, 16, 1));
                foreach (var s in samples)
                {
                    writer.WriteSample(s);
                }
            }
        }
    }

    /// <summary>Reads a 16-bit mono WAV and converts it to 16 kHz 16-bit mono PCM bytes (linear interpolation).</summary>
    internal static byte[] ResampleTo16kPcm(string path)
    {
        using var reader = new WaveFileReader(path);
        var source = new float[reader.SampleCount];
        var buffer = new float[reader.WaveFormat.SampleRate];
        var provider = reader.ToSampleProvider();
        int read, index = 0;
        while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
        {
            Array.Copy(buffer, 0, source, index, Math.Min(read, source.Length - index));
            index += read;
        }
        return ToPcm16k(source, reader.WaveFormat.SampleRate);
    }

    internal static byte[] ToPcm16k(float[] samples, int inputRate)
    {
        const int outputRate = 16000;
        int outCount = (int)((long)samples.Length * outputRate / inputRate);
        var pcm = new byte[outCount * 2];
        for (int i = 0; i < outCount; i++)
        {
            double pos = i * (double)inputRate / outputRate;
            int i0 = (int)pos;
            int i1 = Math.Min(i0 + 1, samples.Length - 1);
            float frac = (float)(pos - i0);
            float v = samples[i0] * (1 - frac) + samples[i1] * frac;
            short s = (short)Math.Clamp(Math.Round(v * 32767f), short.MinValue, short.MaxValue);
            BitConverter.TryWriteBytes(new Span<byte>(pcm, i * 2, 2), s);
        }
        return pcm;
    }
}
