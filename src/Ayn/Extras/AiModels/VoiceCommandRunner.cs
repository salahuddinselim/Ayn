using System;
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

/// <summary>Speaks voice-assistant replies aloud. Only mic-initiated answers are spoken; typed chat stays silent.</summary>
public static class VoiceSpeaker
{
    /// <summary>Set from Settings. When it returns true, nothing is spoken.</summary>
    public static Func<bool> IsMuted = () => false;

    public static void Speak(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || IsMuted()) return;
        Task.Run(() =>
        {
            try
            {
                using var synth = new SpeechSynthesizer();
                synth.Rate = 0;
                synth.Speak(text);
            }
            catch (Exception ex)
            {
                TransactionLogger.Warn("[Voice] speech output unavailable: " + ex.Message);
            }
        });
    }
}
