using System;
using System.IO;
using System.Linq;
using System.Threading;
using Ayn.Agent;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using System.Windows;
using WindowsBuddy.BuddyCapsule.Core;
using WindowsBuddy.Core;
using WindowsBuddy.Tools.Timer;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>Carries out a parsed voice command with the same code the buttons use. Returns the reply text.</summary>
public static class VoiceCommandRunner
{
    public static async Task<string> RunAsync(VoiceCommand command)
    {
        switch (command.Kind)
        {
            case VoiceCommandKind.OpenTab:
                return OpenTab(command.Tab);

            case VoiceCommandKind.LogWater:
            {
                var total = HydrationService.Instance.Add(command.Amount);
                return "Logged " + command.Amount + " ml. Today " + total + " of " + HydrationService.Instance.TargetMl + " ml.";
            }

            case VoiceCommandKind.StartBreak:
                AynExtrasService.Instance.StartBreak(command.Amount);
                return "Break started for " + command.Amount + " minute" + (command.Amount == 1 ? "" : "s") + ".";

            case VoiceCommandKind.SkipBreak:
                return AynExtrasService.Instance.Breaks.Skip() ? "Break skipped." : "There is no break to skip.";

            default:
                return "I did not understand that command.";
        }
    }

    /// <summary>Opens a dock tab in the notch. The UI work runs on the UI thread.</summary>
    private static string OpenTab(string tab)
    {
        if (string.IsNullOrEmpty(tab)) return "Say which tab to open.";
        var app = Application.Current;
        if (app?.Dispatcher == null) return "The notch is not running.";
        app.Dispatcher.BeginInvoke(new Action(() =>
        {
            ToolRouter.Instance.RouteTo(tab);
            CapsuleWindow.Instance?.RequestExpand("Voice command: " + tab);
        }));
        return "Opening " + tab + ".";
    }
}

/// <summary>
/// Speaks voice-assistant replies aloud. Only mic-initiated answers are spoken; typed chat stays silent.
/// Replies use the natural Kokoro voice once its model is downloaded (AI Models). Until then they use a Windows voice.
/// Bengali replies use the Bangla voice (tiny-swara) once it is downloaded. Until then they are not spoken.
/// </summary>
public static class VoiceSpeaker
{
    /// <summary>Set from Settings. When it returns true, nothing is spoken.</summary>
    public static Func<bool> IsMuted = () => false;

    private static readonly Lazy<KokoroCpuVoice> Natural = new(
        () => new KokoroCpuVoice(AiModelCatalog.PathFor(SpeechCatalog.KokoroVoice), VoicesFolder),
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>The natural voice. It loads its model on the first spoken reply.</summary>
    public static KokoroCpuVoice NaturalVoice => Natural.Value;

    /// <summary>Kokoro voice files that ship with Ayn.</summary>
    public static string VoicesFolder => Path.Combine(AppContext.BaseDirectory, "kokoro-voices");

    /// <summary>True only when the model file was downloaded and checked, and the voice files are present.</summary>
    public static bool NaturalVoiceReady => AiModelCatalog.IsDownloaded(SpeechCatalog.KokoroVoice) && Directory.Exists(VoicesFolder);

    /// <summary>The Kokoro voice for replies, from the Reply voice setting.</summary>
    public static string VoiceName => AynExtrasService.Instance.Config.ReplyVoice == "male" ? "am_michael" : "af_heart";

    public static void Speak(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || IsMuted()) return;
        _ = Task.Run(() => SpeakAsync(text));
    }

    /// <summary>Speaks the text and returns when it has finished. Never throws: a voice problem goes to voice.log.</summary>
    public static async Task SpeakAsync(string text, CancellationToken ct = default)
    {
        var spoken = SpeechText.Clean(text);
        if (spoken.Length == 0) return;
        try
        {
            if (SpeechText.HasBengali(spoken))
            {
                if (BanglaVoice.IsReady)
                {
                    try
                    {
                        var voice = BanglaVoice.VoiceFor(AynExtrasService.Instance.Config.BanglaVoice);
                        await BanglaVoice.Shared.SpeakAsync(spoken, voice, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        VoiceLog.Error("Bangla voice failed", ex);
                    }
                    return;
                }
                if (!SpeakWithWindowsVoice(spoken, "bn"))
                {
                    VoiceLog.Info("Reply is in Bengali and the Bangla voice is not downloaded. Download it in Settings > AI Models.");
                }
                return;
            }
            if (NaturalVoiceReady)
            {
                try
                {
                    await Natural.Value.SpeakAsync(spoken, VoiceName, ct).ConfigureAwait(false);
                    return;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    VoiceLog.Error("Natural voice failed; using the Windows voice", ex);
                }
            }
            SpeakWithWindowsVoice(spoken, null);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            VoiceLog.Error("Voice output failed", ex);
        }
    }

    /// <summary>Plays text with a Windows voice. With a language prefix, only a voice in that language is used.</summary>
    private static bool SpeakWithWindowsVoice(string text, string languagePrefix)
    {
        using var synth = new SpeechSynthesizer();
        if (languagePrefix != null)
        {
            var match = synth.GetInstalledVoices()
                .Where(v => v.Enabled && v.VoiceInfo.Culture.Name.StartsWith(languagePrefix, StringComparison.OrdinalIgnoreCase))
                .Select(v => v.VoiceInfo.Name)
                .FirstOrDefault();
            if (match == null) return false;
            synth.SelectVoice(match);
        }
        synth.Rate = 0;
        synth.Speak(text);
        return true;
    }
}
