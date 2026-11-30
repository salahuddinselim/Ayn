using System;
using System.IO;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Voice path without a microphone: Windows speech synthesis makes a WAV, Whisper transcribes it,
/// and the chat model answers. Runs only when AYN_RUN_LLM_TESTS=1 and the models are downloaded.
/// </summary>
public class VoicePipelineTests
{
    [Fact]
    public async Task Speech_IsTranscribed_ThenAnswered()
    {
        if (Environment.GetEnvironmentVariable("AYN_RUN_LLM_TESTS") != "1") return;
        if (!AiModelCatalog.IsDownloaded(SpeechCatalog.WhisperTiny)) return;
        var chatModel = AiModelCatalog.Qwen25Small;
        if (!AiModelCatalog.IsDownloaded(chatModel)) return;

        var wav = Path.Combine(Path.GetTempPath(), "ayn-voice-test.wav");
        using (var synth = new SpeechSynthesizer())
        {
            synth.SetOutputToWaveFile(wav, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
            synth.Speak("What is a good first step to plan my day?");
        }
        var pcm = ReadPcm(wav);

        using var transcriber = new Transcriber();
        await transcriber.LoadAsync();
        var heard = await transcriber.TranscribeAsync(pcm);

        using var chat = new LocalChat();
        await chat.LoadAsync(chatModel);
        var reply = await chat.AskAsync(heard, maxTokens: 120);

        File.AppendAllText(Path.Combine(Path.GetTempPath(), "ayn-llm-results.txt"),
            $"== voice pipeline\nheard: {heard}\nreply: {reply}\n\n");
        Assert.False(string.IsNullOrWhiteSpace(heard));
        Assert.False(string.IsNullOrWhiteSpace(reply));
    }

    /// <summary>Skips the 44-byte WAV header and returns the PCM data.</summary>
    private static byte[] ReadPcm(string wav)
    {
        var bytes = File.ReadAllBytes(wav);
        int index = 12;
        while (index + 8 <= bytes.Length)
        {
            var id = System.Text.Encoding.ASCII.GetString(bytes, index, 4);
            int size = BitConverter.ToInt32(bytes, index + 4);
            if (id == "data")
            {
                var data = new byte[size];
                Array.Copy(bytes, index + 8, data, 0, size);
                return data;
            }
            index += 8 + size + (size % 2);
        }
        throw new InvalidDataException("No data chunk in WAV.");
    }
}
