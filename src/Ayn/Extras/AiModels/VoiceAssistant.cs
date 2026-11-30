using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// Voice on this PC: microphone -> Whisper (speech to text) -> route to a tool (mail, calendar, to-do)
/// or to the local chat model. Models load once and are reused. Nothing leaves the PC.
/// </summary>
public sealed class VoiceAssistant : IDisposable
{
    public static readonly VoiceAssistant Instance = new();

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Transcriber _transcriber = new();
    private readonly LocalChat _chat = new();
    private string _loadedChatId;

    /// <summary>The chat model to use: the user's choice, otherwise the recommendation.</summary>
    public static LocalModel ChosenChatModel()
    {
        var cfg = AynExtrasService.Instance.Config;
        var hw = HardwareDetector.Detect();
        return AiModelCatalog.All.FirstOrDefault(m => m.Id == cfg.AiModelId) ?? AiModelCatalog.Recommend(hw);
    }

    /// <summary>Records, transcribes, routes, and answers. Returns what was heard and the reply.</summary>
    public async Task<(string Heard, string Reply)> ListenAndAnswerAsync(int seconds = 5, CancellationToken ct = default)
    {
        if (!AiModelCatalog.IsDownloaded(SpeechCatalog.WhisperTiny)) throw new InvalidOperationException("Download the speech model first (AI Models).");

        await _gate.WaitAsync(ct);
        try
        {
            if (!_transcriber.Loaded) await _transcriber.LoadAsync(ct);
            var pcm = await MicRecorder.RecordAsync(TimeSpan.FromSeconds(seconds), ct);
            var heard = await _transcriber.TranscribeAsync(pcm, ct);
            return (heard, await AnswerAsync(heard, ct));
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Answers typed or spoken text. Tools are used when the request needs them.</summary>
    public async Task<string> AnswerAsync(string text, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text)) return "I did not hear anything. Try again.";
        var intent = AssistantRouter.Route(text);
        if (intent != AssistantIntent.Chat) return await AssistantTools.RunAsync(intent, text, ct);

        var chatModel = ChosenChatModel();
        if (!AiModelCatalog.IsDownloaded(chatModel)) return "Download the chat model first (AI Models).";
        if (_loadedChatId != chatModel.Id)
        {
            await _chat.LoadAsync(chatModel, ct: ct);
            _loadedChatId = chatModel.Id;
        }
        return await _chat.AskAsync(text, maxTokens: 200, ct: ct);
    }

    public void Dispose()
    {
        _transcriber.Dispose();
        _chat.Dispose();
    }
}
