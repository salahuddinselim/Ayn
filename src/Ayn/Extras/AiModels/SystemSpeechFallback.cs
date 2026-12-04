using System;
using System.Collections.Generic;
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

    /// <summary>
    /// Listens for up to <paramref name="seconds"/> and returns the recognized text, or "" if nothing was heard.
    /// Recognizers are tried in <see cref="SpeechDiagnostics.RecognizerOrder"/>: the UI language first, then Bangla,
    /// so Bengali speech is still recognized when Windows runs in English. Every empty result is logged to voice.log
    /// with the audio level, so a silent microphone and a recognition miss look different.
    /// </summary>
    public static Task<string> RecognizeAsync(int seconds, CancellationToken ct = default) => Task.Run(() =>
    {
        var installed = SpeechRecognitionEngine.InstalledRecognizers().ToList();
        if (installed.Count == 0)
        {
            VoiceLog.Warn("Windows speech: no recognizer is installed.");
            throw new InvalidOperationException(
                "No Windows speech recognizer is installed. Download the speech model in Settings > AI Models, " +
                "or install a speech language pack in Windows Settings > Time & language > Speech.");
        }

        var order = SpeechDiagnostics.RecognizerOrder(CultureInfo.CurrentUICulture.Name,
            installed.Select(r => r.Culture.Name));
        var tried = new List<string>();
        foreach (var culture in order)
        {
            ct.ThrowIfCancellationRequested();
            var info = installed.First(r => string.Equals(r.Culture.Name, culture, StringComparison.OrdinalIgnoreCase));
            tried.Add(culture);
            using var engine = new SpeechRecognitionEngine(info);
            engine.LoadGrammar(new DictationGrammar());
            engine.SetInputToDefaultAudioDevice();
            var result = engine.Recognize(TimeSpan.FromSeconds(seconds));
            var text = result?.Text?.Trim() ?? "";
            if (text.Length > 0)
            {
                VoiceLog.Info("Windows speech (" + culture + ") recognized " + text.Length + " characters.");
                return text;
            }
        }
        VoiceLog.Warn("Windows speech returned no text after " + seconds + " s (tried " + string.Join(", ", tried) +
            "). Speak closer to the microphone, or check the input device in Windows Sound settings.");
        return "";
    }, ct);
}
