using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using WindowsBuddy.Services;

namespace WindowsBuddy.Extras;

public sealed class AynExtrasConfig
{
    public bool BreakEnabled { get; set; } = true;
    public int WorkMinutes { get; set; } = 60;
    public int BreakMinutes { get; set; } = 5;
    public int LongBreakMinutes { get; set; } = 10;

    public bool MealEnabled { get; set; } = true;
    public string LunchTime { get; set; } = "12:30";
    public string DinnerTime { get; set; } = "19:30";

    public bool SalatEnabled { get; set; } = true;
    /// <summary>0 = saved before the reminder policy; 1 = break, prayer and water reminders are off by default.</summary>
    public int ReminderPolicyVersion { get; set; }
    public string SalatMethod { get; set; } = AynSalatService.DefaultMethod;
    /// <summary>The mosque's Jumu'ah time ("HH:mm"), used on Fridays. Blank means the calculated Dhuhr time.</summary>
    public string JumuahTime { get; set; } = "";
    public double Latitude { get; set; } = 23.8103;
    public double Longitude { get; set; } = 90.4125;
    public string TimezoneId { get; set; } = "Asia/Dhaka";

    public string City { get; set; } = "Dhaka";
    public string Country { get; set; } = "Bangladesh";

    // Google (Calendar + Gmail): signed in through the browser with OAuth (PKCE, loopback redirect).
    // The client ID identifies this app to Google; it is not a secret. The refresh token is DPAPI-encrypted on this PC.
    public string GoogleClientId { get; set; } = "";
    public string GoogleRefreshToken { get; set; } = "";
    public bool GoogleConnected { get; set; }


    // Optional: a private iCal address (no sign-in). Stored on this PC only.
    public string CalendarIcsUrl { get; set; } = "";

    // Local AI model chosen by the user (see AiModelCatalog). Empty means: use the recommendation.
    public string AiModelId { get; set; } = "";

    /// <summary>Voice for spoken replies: "female" (af_heart) or "male" (am_michael).</summary>
    public string ReplyVoice { get; set; } = "female";

    /// <summary>The language for speech input: "auto", "en" or "bn". Set in Settings, Reply voice.</summary>
    public string VoiceLanguage { get; set; } = "auto";

    /// <summary>The voice for Bengali replies: "female" (BF) or "male" (BM).</summary>
    public string BanglaVoice { get; set; } = "female";
    /// <summary>GPU choice for the local model: auto, cpu, cuda or vulkan. Auto picks the best installed backend.</summary>
    public string InferenceBackend { get; set; } = "auto";

    public double SettingsTransparency { get; set; }
    public double NotchTransparency { get; set; }

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private static string ConfigPath => Path.Combine(AppPaths.DataDir, "ayn_extras.json");

    public static AynExtrasConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                // The file holds the Google refresh token and calendar URL, so it is encrypted with DPAPI.
                // An older plain-text file is read once here and encrypted on this save.
                var (bytes, wasPlainText) = ProtectedFile.ReadAllBytes(ConfigPath);
                var loaded = JsonSerializer.Deserialize<AynExtrasConfig>(System.Text.Encoding.UTF8.GetString(bytes), Options) ?? new();
                if (wasPlainText) loaded.Save();
                loaded.Sanitize();
                if (loaded.ReminderPolicyVersion < 1)
                {
                    // Stop the work-break and prayer notifications that were on by default.
                    loaded.BreakEnabled = false;
                    loaded.SalatEnabled = false;
                    loaded.ReminderPolicyVersion = 1;
                    loaded.Save();
                }
                return loaded;
            }
        }
        catch { }
        return new();
    }

    public void Sanitize()
    {
        WorkMinutes = Math.Clamp(WorkMinutes, 1, 480);
        BreakMinutes = Math.Clamp(BreakMinutes, 1, 60);
        SettingsTransparency = Math.Clamp(SettingsTransparency, 0, 100);
        NotchTransparency = Math.Clamp(NotchTransparency, 0, 100);
        JumuahTime = AynSalatService.TryParseTime(JumuahTime, out var jumuah)
            ? jumuah.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) : "";
        if (ReplyVoice != "male") ReplyVoice = "female";
        VoiceLanguage = WindowsBuddy.Extras.AiModels.VoiceLanguageRules.Normalize(VoiceLanguage);
        if (BanglaVoice != "male") BanglaVoice = "female";
    }

    public void Save()
    {
        Sanitize();
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            ProtectedFile.WriteAllBytes(ConfigPath, System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this, Options)));
        }
        catch { }
    }
}
