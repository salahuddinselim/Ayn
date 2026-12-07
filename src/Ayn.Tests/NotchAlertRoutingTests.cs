using System;
using System.IO;
using System.Linq;
using System.Text;
using WindowsBuddy.BuddyCapsule.Activity;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.Extras;
using WindowsBuddy.Tools;
using Xunit;

namespace Ayn.Tests;

public class NotchAlertRoutingTests
{
    [Theory]
    [InlineData(AynNudgePriority.Salat, ActivityType.SalatReminder)]
    [InlineData(AynNudgePriority.Break, ActivityType.BreakReminder)]
    [InlineData(AynNudgePriority.Meal, ActivityType.BreakReminder)]
    [InlineData(AynNudgePriority.Info, ActivityType.CompanionMessage)]
    public void NudgePriority_RoutesToThePillType(int priority, ActivityType expected)
    {
        Assert.Equal(expected, AynNudgeRouting.TypeFor(priority));
    }

    [Theory]
    [InlineData(ActivityType.SalatReminder)]
    [InlineData(ActivityType.BreakReminder)]
    [InlineData(ActivityType.MailAlert)]
    [InlineData(ActivityType.CalendarAlert)]
    public void EveryRoutedType_HasAGlyphThatTheNotchCanDraw(ActivityType type)
    {
        Assert.True(NotchGlyphs.Has(AynNudgeRouting.GlyphFor(type)), "missing glyph for " + type);
    }

    [Fact]
    public void GenericAlert_GoesThroughTheNotchRouting_AndFallsBackToAWindowsNotificationOnce()
    {
        // ShowToast used to open the whole widget for every alert. It now goes through ReminderDelivery like
        // mail and calendar: the notch pill when it can show, otherwise one Windows notification.
        var calls = new System.Collections.Generic.List<string>();
        var previous = ReminderDelivery.ToastSink;
        ReminderDelivery.ToastSink = (title, body, _) => calls.Add(title + "|" + body);
        try
        {
            WindowsBuddy.BuddyCapsule.Core.CapsuleWindow.ShowToast("Focus complete", "Time to take a break.",
                null, ActivityType.BreakReminder, "clock");
        }
        finally
        {
            ReminderDelivery.ToastSink = previous;
        }
        Assert.Equal(new[] { "Focus complete|Time to take a break." }, calls);
        Assert.StartsWith("windows", ReminderDelivery.LastDecision);
    }

    [Fact]
    public void MailTap_OpensTheMailDockTab()
    {
        var tool = AynNudgeRouting.ToolFor(ActivityType.MailAlert);
        Assert.Equal("mail", tool);
        Assert.Equal("DockTab_Mail", NotchOpenTriggerRules.DockAutomationId(tool));
    }

    [Fact]
    public void CalendarTap_OpensTheCalendarDockTab()
    {
        var tool = AynNudgeRouting.ToolFor(ActivityType.CalendarAlert);
        Assert.Equal("calendar", tool);
        Assert.Equal("DockTab_Calendar", NotchOpenTriggerRules.DockAutomationId(tool));
    }

    [Fact]
    public void SalatAndBreak_OpenTheirOwnPages()
    {
        Assert.Equal("salat", AynNudgeRouting.ToolFor(ActivityType.SalatReminder));
        Assert.Equal("breaks", AynNudgeRouting.ToolFor(ActivityType.BreakReminder));
    }

    [Theory]
    [InlineData(ActivityType.SalatReminder, AlertChime.Salat)]
    [InlineData(ActivityType.BreakReminder, AlertChime.Break)]
    [InlineData(ActivityType.MailAlert, AlertChime.Ping)]
    [InlineData(ActivityType.CalendarAlert, AlertChime.Ping)]
    [InlineData(ActivityType.HydrationReminder, AlertChime.Water)]
    public void Chime_IsChosenForEachAlertType(ActivityType type, AlertChime expected)
    {
        Assert.Equal(expected, AlertChimes.ChimeFor(type));
    }

    [Fact]
    public void Chime_IsNotPlayedForPlainTypes()
    {
        Assert.Null(AlertChimes.ChimeFor(ActivityType.ClipboardCopied));
    }

    [Theory]
    [InlineData(AlertChime.Salat)]
    [InlineData(AlertChime.Break)]
    [InlineData(AlertChime.Ping)]
    [InlineData(AlertChime.BreakComplete)]
    [InlineData(AlertChime.StandUp)]
    [InlineData(AlertChime.Meal)]
    [InlineData(AlertChime.Water)]
    [InlineData(AlertChime.YouTube)]
    public void Chime_BuildsAValidPcmWav(AlertChime chime)
    {
        var wav = AlertChimes.BuildWav(chime);
        Assert.True(wav.Length > 44, "WAV has no audio data");
        Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal("fmt ", Encoding.ASCII.GetString(wav, 12, 4));
        Assert.Equal(1, BitConverter.ToInt16(wav, 20));                 // PCM
        Assert.Equal(1, BitConverter.ToInt16(wav, 22));                 // mono
        Assert.Equal(AlertChimes.SampleRate, BitConverter.ToInt32(wav, 24));
        Assert.Equal(16, BitConverter.ToInt16(wav, 34));                // 16-bit
        Assert.Equal("data", Encoding.ASCII.GetString(wav, 36, 4));
        Assert.Equal(wav.Length - 44, BitConverter.ToInt32(wav, 40));   // declared data size matches
    }

    [Fact]
    public void Every_Chime_BelongsToASettingsCategory()
    {
        // A chime with no category could not be switched off on its own, so every chime must map to one listed in Settings.
        foreach (var chime in Enum.GetValues<AlertChime>())
            Assert.Contains(AlertChimes.CategoryFor(chime), AlertChimes.Categories);
    }

    [Fact]
    public void Breaks_AndStandUp_ShareOneCategory()
    {
        Assert.Equal("breaks", AlertChimes.CategoryFor(AlertChime.Break));
        Assert.Equal("breaks", AlertChimes.CategoryFor(AlertChime.BreakComplete));
        Assert.Equal("breaks", AlertChimes.CategoryFor(AlertChime.StandUp));
    }

    [Fact]
    public void Every_Chime_HasADistinctSound()
    {
        // Each notification type must be recognisable by ear, so no two chimes may be identical.
        var chimes = Enum.GetValues<AlertChime>();
        var sounds = chimes.Select(c => Convert.ToBase64String(AlertChimes.BuildWav(c))).ToList();
        Assert.Equal(chimes.Length, sounds.Distinct().Count());
    }

    [Fact]
    public void Chime_HasSoundAndDoesNotClip()
    {
        var samples = AlertChimes.Synthesize(AlertChime.Salat);
        int peak = 0;
        foreach (var s in samples) peak = Math.Max(peak, Math.Abs((int)s));
        Assert.InRange(peak, 1000, short.MaxValue);
    }

    [Fact]
    public void Chime_IsSilentWhenMuted()
    {
        var before = AlertChimes.IsMuted;
        try
        {
            AlertChimes.IsMuted = () => true;
            // Muted play returns immediately and must not throw.
            AlertChimes.Play(AlertChime.Ping);
        }
        finally
        {
            AlertChimes.IsMuted = before;
        }
    }
}
