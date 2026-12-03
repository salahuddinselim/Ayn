using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.ML.OnnxRuntime;
using Ayn.Agent.Models;
using Microsoft.ML.OnnxRuntime.Tensors;
using NAudio.Wave;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// The Bangla (Bengali) reply voice: the tiny-swara ONNX model (Apache-2.0, downloaded with consent and checked
/// against its SHA-256) with the espeak-ng phonemizer that ships with Ayn. Two voices: BF (female) and BM (male).
/// The model runs on the CPU. Everything it needs is checked before the first use.
/// </summary>
public sealed class BanglaVoice : IDisposable
{
    public const int SampleRate = 24000;
    public static readonly string[] Speakers = { "BF", "BM" };

    // SHA-256 of the files Ayn ships with (the same values are recorded in the tests and in the Assets README).
    public const string InventorySha256 = "ac19dcd4fbd16daa9d6a446ebc99ee560c554072cf4d6f124479da12beb2f34e";
    public const string LexiconSha256 = "68f02681f0515d645a4443ca2e79953428e9084f28df3fae7e945c2668e86e1b";
    public const string EspeakExeSha256 = "3080ec3822c1b266ef557c710bc79a97d20a7ab133a34bac308b81ab0afc733e";
    public const string EspeakDllSha256 = "e737572df0a35a32b7bd444537c661c1c916b13b0b91351030c7f1d531307beb";

    private static readonly Regex Spaces = new(@"\s+");
    private static readonly Regex SentenceBreak = new(@"(?<=[.!?।…])\s+");
    private static readonly Regex SentenceEnd = new(@"[.!?।…][""'’”)\]]*$");

    private readonly object _gate = new();
    private InferenceSession? _session;
    private BanglaFrontend? _frontend;
    private bool _disposed;

    /// <summary>The single shared voice. The model loads on the first reply.</summary>
    public static BanglaVoice Shared { get; } = new();

    public static string AssetsFolder => Path.Combine(AppContext.BaseDirectory, "bangla-voice");
    public static string EspeakFolder => Path.Combine(AppContext.BaseDirectory, "espeak-ng");
    public static string EspeakExe => Path.Combine(EspeakFolder, "espeak-ng.exe");
    public static string EspeakDataFolder => Path.Combine(EspeakFolder, "espeak-ng-data");

    /// <summary>True when the program and the data that ship with Ayn are present.</summary>
    public static bool RuntimeFilesPresent =>
        File.Exists(EspeakExe) && Directory.Exists(EspeakDataFolder)
        && File.Exists(Path.Combine(AssetsFolder, "inventory.json")) && File.Exists(Path.Combine(AssetsFolder, "lexicon.json"));

    /// <summary>True only when the model was downloaded and checked, and the shipped files are present.</summary>
    public static bool IsReady => RuntimeFilesPresent && AiModelCatalog.IsDownloaded(SpeechCatalog.BanglaVoice);

    /// <summary>The voice for the Bangla setting: "male" is BM, anything else is BF.</summary>
    public static string VoiceFor(string setting) => setting == "male" ? "BM" : "BF";

    /// <summary>Speaks the text through the speakers and returns when it has finished.</summary>
    public async Task SpeakAsync(string text, string voice, CancellationToken ct = default)
    {
        var samples = await SynthesizeAsync(text, voice, ct).ConfigureAwait(false);
        await PlayAsync(samples, ct).ConfigureAwait(false);
    }

    /// <summary>The audio for the text at 24 kHz mono, without playing it.</summary>
    public Task<float[]> SynthesizeAsync(string text, string voice, CancellationToken ct = default) =>
        Task.Run(() => Synthesize(text, voice, ct), ct);

    internal float[] Synthesize(string text, string voice, CancellationToken ct)
    {
        if (Array.IndexOf(Speakers, voice) < 0) throw new ArgumentException("Unknown voice " + voice + ".", nameof(voice));
        lock (_gate)
        {
            ThrowIfDisposed();
            ct.ThrowIfCancellationRequested();
            var sentences = SplitSentences(text);
            if (sentences.Count == 0) throw new ArgumentException("Text is empty.", nameof(text));

            var frontend = Frontend();
            var session = Session();
            var parts = new List<float[]>();
            foreach (var sentence in sentences)
            {
                ct.ThrowIfCancellationRequested();
                parts.Add(SynthesizeSentence(sentence, voice, frontend, session));
            }
            return Join(parts);
        }
    }

    private static float[] SynthesizeSentence(string sentence, string voice, BanglaFrontend frontend, InferenceSession session)
    {
        var phones = frontend.Phonemize(sentence, (piece, espeakVoice) =>
            EspeakNgRunner.Phonemize(EspeakExe, EspeakFolder, EspeakDataFolder, espeakVoice, piece));

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("tokens", new DenseTensor<long>(phones.Ids, new[] { 1, phones.Ids.Length })),
            NamedOnnxValue.CreateFromTensor("stress", new DenseTensor<long>(phones.Stress, new[] { 1, phones.Stress.Length })),
            NamedOnnxValue.CreateFromTensor("voice", new DenseTensor<long>(new long[] { Array.IndexOf(Speakers, voice) }, new[] { 1 })),
            NamedOnnxValue.CreateFromTensor("speed", new DenseTensor<float>(new[] { 1f }, new[] { 1 })),
            NamedOnnxValue.CreateFromTensor("pitch_shift", new DenseTensor<float>(new[] { 0f }, new[] { 1 })),
            NamedOnnxValue.CreateFromTensor("pitch_range", new DenseTensor<float>(new[] { 1f }, new[] { 1 })),
        };
        using var results = session.Run(inputs, new[] { "audio", "durations" }, new RunOptions());
        var audio = results.First(r => r.Name == "audio").AsTensor<float>().ToArray();
        if (audio.Length == 0 || audio.Any(v => !float.IsFinite(v)))
        {
            throw new InvalidOperationException("The Bangla model returned empty or invalid audio.");
        }
        // Same peak normalisation as the model's own inference code.
        float peak = audio.Max(v => Math.Abs(v));
        if (peak > 0)
        {
            for (int i = 0; i < audio.Length; i++) audio[i] = audio[i] * (0.9f / peak);
        }
        return audio;
    }

    private BanglaFrontend Frontend()
    {
        EnsureRuntimeVerified();
        return _frontend ??= BanglaFrontend.Load(
            Path.Combine(AssetsFolder, "inventory.json"),
            Path.Combine(AssetsFolder, "lexicon.json"));
    }

    private InferenceSession Session()
    {
        return _session ??= new InferenceSession(AiModelCatalog.PathFor(SpeechCatalog.BanglaVoice), new SessionOptions
        {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
        });
    }

    private static string? _verifiedError;
    private static bool _verified;
    private static readonly object VerifyGate = new();

    /// <summary>Checks the shipped files once. A file that does not match its pinned hash is never used.</summary>
    internal static void EnsureRuntimeVerified()
    {
        lock (VerifyGate)
        {
            if (!_verified)
            {
                _verified = true;
                _verifiedError = Verify(
                    (Path.Combine(AssetsFolder, "inventory.json"), InventorySha256),
                    (Path.Combine(AssetsFolder, "lexicon.json"), LexiconSha256),
                    (EspeakExe, EspeakExeSha256),
                    (Path.Combine(EspeakFolder, "libespeak-ng.dll"), EspeakDllSha256));
            }
            if (_verifiedError != null) throw new InvalidOperationException(_verifiedError);
        }
    }

    private static string? Verify(params (string Path, string Sha256)[] files)
    {
        foreach (var (path, sha) in files)
        {
            if (!File.Exists(path)) return "A Bangla voice file is missing: " + Path.GetFileName(path) + ".";
            var actual = ModelFiles.Sha256HexAsync(path, CancellationToken.None).GetAwaiter().GetResult();
            if (!string.Equals(actual, sha, StringComparison.OrdinalIgnoreCase))
            {
                return "A Bangla voice file failed its checksum and was not used: " + Path.GetFileName(path) + ".";
            }
        }
        return null;
    }

    /// <summary>Splits a reply at sentence endings, as the model's own code does. A sentence without an ending gets a full stop.</summary>
    public static List<string> SplitSentences(string text)
    {
        var cleaned = Spaces.Replace(text ?? "", " ").Trim();
        var result = new List<string>();
        if (cleaned.Length == 0) return result;
        foreach (var part in SentenceBreak.Split(cleaned))
        {
            var sentence = part.Trim();
            if (sentence.Length == 0) continue;
            if (!SentenceEnd.IsMatch(sentence)) sentence += ".";
            result.Add(sentence);
        }
        return result;
    }

    private static float[] Join(List<float[]> parts)
    {
        if (parts.Count == 1) return parts[0];
        // A short silence between sentences keeps the pauses natural.
        int silence = SampleRate * 15 / 100;
        var output = new float[parts.Sum(p => p.Length) + silence * (parts.Count - 1)];
        int at = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            Array.Copy(parts[i], 0, output, at, parts[i].Length);
            at += parts[i].Length + (i < parts.Count - 1 ? silence : 0);
        }
        return output;
    }

    public static async Task PlayAsync(float[] samples, CancellationToken ct)
    {
        var pcm = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short s = (short)Math.Clamp(Math.Round(samples[i] * 32767f), short.MinValue, short.MaxValue);
            BitConverter.TryWriteBytes(new Span<byte>(pcm, i * 2, 2), s);
        }
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var waveOut = new WaveOutEvent();
        using var stream = new RawSourceWaveStream(new MemoryStream(pcm), new WaveFormat(SampleRate, 16, 1));
        waveOut.PlaybackStopped += (_, _) => done.TrySetResult(true);
        using var registration = ct.Register(() =>
        {
            try { waveOut.Stop(); } catch (Exception) { }
        });
        waveOut.Init(stream);
        waveOut.Play();
        await done.Task.ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(BanglaVoice));
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _session?.Dispose();
            _session = null;
        }
    }
}
