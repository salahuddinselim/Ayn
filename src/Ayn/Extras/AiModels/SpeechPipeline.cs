using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using Whisper.net;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>Speech models. Whisper tiny is multilingual (Bengali and English) and about 74 MB.</summary>
public static class SpeechCatalog
{
    public static readonly LocalModel WhisperTiny = new(
        "whisper-tiny", "Whisper tiny (speech to text)", "ggml-tiny.bin",
        "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-tiny.bin",
        77_691_713L,
        "be07e048e1e599ad46341c8d2a135645097a538221678b7acdd1b1919c6e1b21",
        "CPU, any",
        "Multilingual speech recognition, Bengali and English. About 74 MB.");

    /// <summary>Natural English voice (Kokoro 82M), male or female. Runs on the CPU. Downloaded only with the user's consent.</summary>
    public static readonly LocalModel KokoroVoice = new(
        "kokoro-82m", "Kokoro 82M (natural voice)", "kokoro.onnx",
        "https://github.com/Lyrcaxis/KokoroSharpBinaries/releases/download/v2.0.0/kokoro.onnx",
        325_508_342L,
        "0cfd5e79aab70a3d8c1a57dc639835110ddb32c9f5ff4fdd1f4db202ea43bb05",
        "CPU, any",
        "Natural-sounding English voice, male or female. About 310 MB.");

    /// <summary>
    /// Bangla (Bengali) reply voice: the tiny-swara model (Apache-2.0), female and male. About 8 MB. It needs the
    /// espeak-ng program that ships with Ayn to turn Bengali text into sounds. Downloaded only with the user's consent.
    /// </summary>
    public static readonly LocalModel BanglaVoice = new(
        "tiny-swara-bn", "Bangla voice (tiny-swara)", "tiny-swara-int8.onnx",
        "https://huggingface.co/Xeven7/tiny-swara/resolve/main/onnx/tiny-swara-int8.onnx",
        8_643_037L,
        "f3080233715cf22ebf519cfc1f81a8ebe4c937c0cdce0285b2cf51998c64eabb",
        "CPU, any",
        "Bengali voice, female and male. About 8 MB. Speaks Bengali replies.");
}

/// <summary>Records from the default microphone as 16 kHz mono PCM.</summary>
public static class MicRecorder
{
    /// <summary>What a recording produced: the audio, why it ended, and how long each part took.</summary>
    public sealed record Recording(byte[] Pcm, RecordingEnd Reason, double SpeechSeconds, long ElapsedMs);

    /// <summary>
    /// Records until the speaker pauses after speaking, or until <paramref name="maxDuration"/>. A fixed-length
    /// recording always waited out the whole window, which is most of the delay after a short question.
    /// </summary>
    public static async Task<Recording> RecordUntilSilenceAsync(TimeSpan maxDuration, CancellationToken ct = default)
    {
        var format = new WaveFormat(16000, 16, 1);
        var stream = new MemoryStream();
        var endpointer = new SpeechEndpointer(maxMs: (int)maxDuration.TotalMilliseconds);
        var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new object();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using var waveIn = new WaveInEvent { WaveFormat = format, BufferMilliseconds = SpeechEndpointer.ChunkMs };
        waveIn.DataAvailable += (_, e) =>
        {
            lock (gate)
            {
                if (finished.Task.IsCompleted) return;
                stream.Write(e.Buffer, 0, e.BytesRecorded);
                var chunk = new byte[e.BytesRecorded];
                Buffer.BlockCopy(e.Buffer, 0, chunk, 0, e.BytesRecorded);
                if (endpointer.Feed(SpeechDiagnostics.Measure(chunk).Rms)) finished.TrySetResult(true);
            }
        };
        waveIn.RecordingStopped += (_, _) => stopped.TrySetResult(true);
        using var cancel = ct.Register(() => finished.TrySetCanceled());
        waveIn.StartRecording();
        try
        {
            // The endpointer always ends by the maximum; the extra two seconds only guard against a stalled device.
            await Task.WhenAny(finished.Task, Task.Delay(maxDuration + TimeSpan.FromSeconds(2), CancellationToken.None));
            if (!finished.Task.IsCompleted) finished.TrySetResult(true);
            await finished.Task;
        }
        finally
        {
            waveIn.StopRecording();
        }
        await Task.WhenAny(stopped.Task, Task.Delay(TimeSpan.FromSeconds(2), CancellationToken.None));
        byte[] pcm;
        lock (gate)
        {
            pcm = stream.ToArray();
        }
        return new Recording(pcm, endpointer.Reason, endpointer.SpeechMs / 1000.0, clock.ElapsedMilliseconds);
    }

    public static async Task<byte[]> RecordAsync(TimeSpan duration, CancellationToken ct = default)
    {
        var format = new WaveFormat(16000, 16, 1);
        using var stream = new MemoryStream();
        using var done = new SemaphoreSlim(0, 1);
        using var waveIn = new WaveInEvent { WaveFormat = format, BufferMilliseconds = 100 };
        waveIn.DataAvailable += (_, e) => stream.Write(e.Buffer, 0, e.BytesRecorded);
        waveIn.RecordingStopped += (_, _) => done.Release();
        waveIn.StartRecording();
        try
        {
            await Task.Delay(duration, ct);
        }
        finally
        {
            waveIn.StopRecording();
        }
        await done.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
        return stream.ToArray();
    }
}

/// <summary>Speech to text with Whisper. Uses the language the speaker uses (auto-detect between Bengali and English).</summary>
public sealed class Transcriber : IDisposable
{
    private WhisperFactory _factory;

    public bool Loaded => _factory != null;

    public Task LoadAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        Dispose();
        _factory = WhisperFactory.FromPath(AiModelCatalog.PathFor(SpeechCatalog.WhisperTiny));
    }, ct);

    /// <summary>Converts 16 kHz mono 16-bit PCM bytes to text.</summary>
    /// <summary>
    /// Converts speech to text. With the language set to English or Bangla, Whisper is told that language. With Auto it
    /// detects the language, and audible audio that comes back empty gets a Bangla pass.
    /// </summary>
    public async Task<string> TranscribeAsync(byte[] pcm16Mono16k, CancellationToken ct = default, string language = VoiceLanguageRules.Auto)
    {
        if (_factory == null) throw new InvalidOperationException("Speech model is not loaded.");
        language = VoiceLanguageRules.Normalize(language);
        var samples = new float[pcm16Mono16k.Length / 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short s = BitConverter.ToInt16(pcm16Mono16k, i * 2);
            samples[i] = s / 32768f;
        }
        var audio = SpeechDiagnostics.Describe(pcm16Mono16k);
        string heard;
        if (language != VoiceLanguageRules.Auto)
        {
            heard = await RunPassAsync(samples, language, ct);
            VoiceLog.Info("Whisper pass with the language set to " + language + " (" + audio + ").");
        }
        else
        {
            heard = await RunPassAsync(samples, "auto", ct);
            if (heard.Length == 0 && SpeechDiagnostics.Measure(pcm16Mono16k).Peak >= SpeechDiagnostics.SilentPeak)
            {
                // Auto-detect often returns nothing for short Bangla phrases. Audible audio gets one more pass forced to Bangla.
                VoiceLog.Info("Whisper auto-detect was empty for audible audio (" + audio + "); retrying with Bangla (bn).");
                heard = await RunPassAsync(samples, "bn", ct);
            }
        }

        if (heard.Length == 0)
        {
            VoiceLog.Warn("Whisper returned no text (" + audio + "). Speak closer to the microphone, or check the input device.");
        }
        else
        {
            // Only non-sensitive metrics are logged: length and which script came back. The words themselves stay out of the log.
            VoiceLog.Info("Whisper recognized " + heard.Length + " characters, script: " + (SpeechText.HasBengali(heard) ? "Bangla" : "Latin") + ".");
        }
        return heard;
    }

    private async Task<string> RunPassAsync(float[] samples, string language, CancellationToken ct)
    {
        using var processor = _factory.CreateBuilder().WithLanguage(language).Build();
        var text = new System.Text.StringBuilder();
        await foreach (var segment in processor.ProcessAsync(samples, ct))
        {
            text.Append(segment.Text);
        }
        return text.ToString().Trim();
    }

    public void Dispose()
    {
        _factory?.Dispose();
        _factory = null;
    }
}
