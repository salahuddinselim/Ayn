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

    /// <summary>
    /// Bangla speech recognition: Whisper large-v3-turbo (5-bit). Whisper tiny is too small for Bengali and hears it as
    /// Latin text, so Bangla speech is transcribed again with this model. Downloaded only with the user's consent.
    /// </summary>
    public static readonly LocalModel WhisperBanglaLarge = new(
        "whisper-large-v3-turbo-q5", "Bangla speech recognition (Whisper turbo)", "ggml-large-v3-turbo-q5_0.bin",
        "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q5_0.bin",
        574_041_195L,
        "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2",
        "CPU, 8 GB RAM",
        "Hears Bangla speech as Bengali text. Best accuracy. About 550 MB.");

    /// <summary>
    /// The Bangla speech models, best first. Whisper small (5-bit) was tried and left out: on Bangla speech it returned
    /// Hindi script or unrelated words every time.
    /// </summary>
    public static readonly LocalModel[] BanglaSpeechModels = { WhisperBanglaLarge };

    /// <summary>The best downloaded Bangla speech model, or null when none is downloaded.</summary>
    public static LocalModel InstalledBanglaSpeechModel() => BanglaSpeechModels.FirstOrDefault(AiModelCatalog.IsDownloaded);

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

/// <summary>
/// Speech to text with Whisper. Whisper tiny handles English and the first pass. Bangla speech goes to a larger
/// Bangla speech model (<see cref="SpeechCatalog.BanglaSpeechModels"/>) when one is downloaded, because tiny hears
/// Bengali as Latin text.
/// </summary>
public sealed class Transcriber : IDisposable
{
    private WhisperFactory _factory;
    private WhisperFactory _banglaFactory;
    private LocalModel _banglaModel;
    private static int _toldBanglaSpeechMissing;

    public bool Loaded => _factory != null;

    public Task LoadAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        Dispose();
        _factory = WhisperFactory.FromPath(AiModelCatalog.PathFor(SpeechCatalog.WhisperTiny));
    }, ct);

    /// <summary>
    /// Converts 16 kHz mono 16-bit PCM to text. With the language set to English, tiny is told English. With Bangla,
    /// the Bangla speech model is told Bengali. With Auto, tiny detects the language first and speech that sounds like
    /// Bangla is transcribed again with the Bangla speech model.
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
        bool audible = SpeechDiagnostics.Measure(pcm16Mono16k).Peak >= SpeechDiagnostics.SilentPeak;
        string heard;
        if (language == VoiceLanguageRules.Bangla)
        {
            heard = await RunBanglaPassAsync(samples, ct);
            VoiceLog.Info("Whisper pass with the language set to bn (" + audio + ").");
        }
        else if (language == VoiceLanguageRules.English)
        {
            (heard, _) = await RunPassAsync(_factory, samples, language, ct);
            VoiceLog.Info("Whisper pass with the language set to en (" + audio + ").");
        }
        else
        {
            var (first, detected) = await RunPassAsync(_factory, samples, "auto", ct);
            heard = first;
            if (VoiceLanguageRules.NeedsBanglaPass(detected, first, audible))
            {
                // Tiny hears Bangla as Latin text (or nothing). Speech that sounds like Bangla gets a pass on the Bangla model.
                VoiceLog.Info("Whisper auto-detect said '" + (detected ?? "?") + "' with " + (SpeechText.HasBengali(first) ? "Bangla" : "Latin")
                    + " script (" + audio + "); transcribing again as Bangla.");
                var again = await RunBanglaPassAsync(samples, ct);
                if (again.Length > 0) heard = again;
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

    /// <summary>Transcribes as Bengali on the best downloaded Bangla speech model, or on tiny when none is downloaded.</summary>
    private async Task<string> RunBanglaPassAsync(float[] samples, CancellationToken ct)
    {
        var factory = await BanglaFactoryAsync(ct);
        if (factory == null)
        {
            VoiceLog.Info("No Bangla speech model is downloaded; using Whisper tiny for Bangla. Download one in Settings > AI Models.");
            if (Interlocked.Exchange(ref _toldBanglaSpeechMissing, 1) == 0)
            {
                try
                {
                    WindowsBuddy.BuddyCapsule.Core.CapsuleWindow.ShowToast("Bangla speech model not installed",
                        "Download it in Settings > AI Models so Ayn understands Bangla.");
                }
                catch (Exception ex)
                {
                    // The notice is a courtesy: a notch problem must never stop the transcription.
                    VoiceLog.Error("Could not show the Bangla speech model notice", ex);
                }
            }
            factory = _factory;
        }
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var (text, _) = factory == _factory
            ? await RunPassAsync(factory, samples, VoiceLanguageRules.Bangla, ct)
            : await RunPassAsync(factory, samples, VoiceLanguageRules.Bangla, ct, BanglaAudioContext(samples.Length), BanglaThreads);
        text = SpeechText.CollapseRepeats(text);
        VoiceLog.Info("Timing: Bangla pass on " + (factory == _factory ? SpeechCatalog.WhisperTiny.Id : _banglaModel.Id) + " took " + clock.ElapsedMilliseconds + " ms.");
        return text;
    }

    /// <summary>Loads the best downloaded Bangla speech model on first use and keeps it. Null when none is downloaded.</summary>
    private async Task<WhisperFactory> BanglaFactoryAsync(CancellationToken ct)
    {
        var model = SpeechCatalog.InstalledBanglaSpeechModel();
        if (model == null) return null;
        if (_banglaFactory != null && _banglaModel?.Id == model.Id) return _banglaFactory;
        var load = System.Diagnostics.Stopwatch.StartNew();
        var factory = await Task.Run(() => WhisperFactory.FromPath(AiModelCatalog.PathFor(model)), ct);
        _banglaFactory?.Dispose();
        _banglaFactory = factory;
        _banglaModel = model;
        VoiceLog.Info("Timing: Bangla speech model " + model.Id + " loaded in " + load.ElapsedMilliseconds + " ms.");
        return _banglaFactory;
    }

    /// <summary>
    /// Threads for the Bangla model. Whisper uses 4 by default; on a 12-thread Ryzen 5 7500F, 10 threads took a short
    /// phrase from about 15 s to about 10 s. Two threads are left for Windows and the app.
    /// </summary>
    public static int BanglaThreads => Math.Clamp(Environment.ProcessorCount - 2, 2, 10);

    /// <summary>
    /// The encoder window for the Bangla model, sized to the recording. Whisper always encodes 30 s (1500 frames),
    /// which is most of the time for a 3 s question. The recording's own frames plus a margin of 256 took a short phrase
    /// from about 10 s to about 2.5 s with the same text. A margin of 128 made Whisper repeat itself.
    /// </summary>
    public static int BanglaAudioContext(int sampleCount) =>
        Math.Clamp((int)Math.Ceiling(sampleCount / 16000.0 / 30.0 * 1500) + 256, 384, 1500);

    /// <summary>Runs one Whisper pass. Returns the text and the language Whisper used (detected, with "auto").</summary>
    private static async Task<(string Text, string Language)> RunPassAsync(WhisperFactory factory, float[] samples, string language, CancellationToken ct,
        int audioContext = 0, int threads = 0)
    {
        var builder = factory.CreateBuilder().WithLanguage(language);
        if (audioContext > 0) builder = builder.WithAudioContextSize(audioContext);
        if (threads > 0) builder = builder.WithThreads(threads);
        using var processor = builder.Build();
        var text = new System.Text.StringBuilder();
        string detected = null;
        await foreach (var segment in processor.ProcessAsync(samples, ct))
        {
            text.Append(segment.Text);
            detected ??= segment.Language;
        }
        return (text.ToString().Trim(), detected);
    }

    public void Dispose()
    {
        _factory?.Dispose();
        _factory = null;
        _banglaFactory?.Dispose();
        _banglaFactory = null;
        _banglaModel = null;
    }
}
