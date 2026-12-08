using System;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>The language the speaker uses, as chosen in Settings. Auto lets Whisper decide, which often gives Latin text for Bangla.</summary>
public static class VoiceLanguageRules
{
    public const string Auto = "auto";
    public const string English = "en";
    public const string Bangla = "bn";

    /// <summary>Any unknown value becomes Auto, so a bad or old setting never blocks voice.</summary>
    public static string Normalize(string value) => value switch
    {
        English => English,
        Bangla => Bangla,
        _ => Auto,
    };

    /// <summary>
    /// The reply-language rule added to the system prompt. Bangla and English lock the reply to that language, so a
    /// reply never switches language partway through. Auto keeps the user's own language.
    /// </summary>
    /// <summary>
    /// The reply rule for one spoken request. With Auto, a request heard as Bangla or Banglish gets a Bengali-script
    /// reply: Banglish has no Bengali letters, so it would otherwise be read aloud by the English voice.
    /// </summary>
    public static string ReplyRuleFor(string language, string heard) =>
        Normalize(language) == Auto && (SpeechText.HasBengali(heard) || Ayn.Agent.BanglishNormalizer.IsLikelyBanglish(heard))
            ? ReplyRule(Bangla)
            : ReplyRule(language);

    /// <summary>
    /// Languages Whisper tiny reports for Bangla speech. Tiny often mistakes Bengali for a nearby language.
    /// </summary>
    public static readonly System.Collections.Generic.IReadOnlySet<string> BanglaLikeLanguages =
        new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bn", "as", "hi", "ur", "ne", "or", "sa" };

    /// <summary>
    /// With Auto, whether a first pass on Whisper tiny should be transcribed again as Bangla on the Bangla speech model:
    /// tiny detected a Bangla-like language, returned Bengali letters (tiny's Bengali is poor), returned Banglish, or
    /// returned nothing for audible audio.
    /// </summary>
    public static bool NeedsBanglaPass(string detectedLanguage, string heard, bool audible)
    {
        if (string.IsNullOrWhiteSpace(heard)) return audible;
        if (!string.IsNullOrEmpty(detectedLanguage) && BanglaLikeLanguages.Contains(detectedLanguage)) return true;
        return SpeechText.HasBengali(heard) || Ayn.Agent.BanglishNormalizer.IsLikelyBanglish(heard);
    }

    /// <summary>True when the reply rule for this request asks for Bengali script.</summary>
    public static bool WantsBengaliReply(string language, string heard) => ReplyRuleFor(language, heard) == ReplyRule(Bangla);

    public static string ReplyRule(string language) => Normalize(language) switch
    {
        Bangla => "Reply only in Bengali script, even when the user writes in Banglish or English. Never switch language partway through a reply, and do not translate the user's words into English.",
        English => "Reply only in English, even when the user writes in Bangla or Banglish. Never switch language partway through a reply.",
        _ => "Reply in the language and script the user writes or speaks in. Never switch language partway through a reply.",
    };
}

/// <summary>
/// Decides whether a recording is worth transcribing. Whisper turns quiet room noise into words when it is given silence,
/// and those words were then answered as if the user had asked them. A recording with no speech is not transcribed.
/// </summary>
public static class VoiceInputGate
{
    /// <summary>Shorter speech than this is a click or a cough, not a question.</summary>
    public const double MinSpeechSeconds = 0.3;

    public static bool ShouldTranscribe(RecordingEnd reason, double speechSeconds, double peak) =>
        reason != RecordingEnd.NoSpeech
        && speechSeconds >= MinSpeechSeconds
        && peak >= SpeechDiagnostics.SilentPeak;
}
