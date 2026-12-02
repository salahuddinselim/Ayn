using System;
using System.Globalization;
using System.Linq;
using System.Speech.Recognition;
using System.Threading;
using System.Threading.Tasks;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// Windows speech recognition, used while the Whisper model is still downloading so voice works at once.
/// Needs a Windows speech recognizer, which comes with a speech language pack.
/// </summary>
public static class SystemSpeechFallback
{
    /// <summary>The installed recognizer for the UI language, else the same language, else any. Null if none is installed.</summary>
    public static RecognizerInfo FindRecognizer()
    {
        var installed = SpeechRecognitionEngine.InstalledRecognizers();
        var ui = CultureInfo.CurrentUICulture;
        return installed.FirstOrDefault(r => string.Equals(r.Culture.Name, ui.Name, StringComparison.OrdinalIgnoreCase))
            ?? installed.FirstOrDefault(r => string.Equals(r.Culture.TwoLetterISOLanguageName, ui.TwoLetterISOLanguageName, StringComparison.OrdinalIgnoreCase))
            ?? installed.FirstOrDefault();
    }

    /// <summary>Listens for up to <paramref name="seconds"/> and returns the recognized text, or "" if nothing was heard.</summary>
    public static Task<string> RecognizeAsync(int seconds, CancellationToken ct = default) => Task.Run(() =>
    {
        var info = FindRecognizer() ?? throw new InvalidOperationException(
            "No Windows speech recognizer is installed. Download the speech model in Settings > AI Models, " +
            "or install a speech language pack in Windows Settings > Time & language > Speech.");
        using var engine = new SpeechRecognitionEngine(info);
        engine.LoadGrammar(new DictationGrammar());
        engine.SetInputToDefaultAudioDevice();
        ct.ThrowIfCancellationRequested();
        var result = engine.Recognize(TimeSpan.FromSeconds(seconds));
        return result?.Text ?? "";
    }, ct);
}
