using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Conditions;
using FlaUI.UIA3;
using Xunit;

namespace Ayn.UiTests;

/// <summary>
/// UI checks that drive the real app through UI Automation. Each test runs against a throwaway
/// data folder (AYN_DATA_DIR), so the user's own profile is never touched. Set AYN_EXE to choose the
/// build; if it is not set, the installed Ayn is used.
/// </summary>
public sealed class AynUiTests : IDisposable
{
    private readonly string _dataDir;
    private Application _app;
    private readonly UIA3Automation _automation = new();

    public AynUiTests()
    {
        _dataDir = Path.Combine(Path.GetTempPath(), "AynUiTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dataDir);
        // Mark first run as finished so `settings` opens Settings instead of the setup wizard.
        string profile = Path.Combine(_dataDir, "Local", "Ayn");
        Directory.CreateDirectory(profile);
        File.WriteAllText(Path.Combine(profile, "startup.initialized"), "1");
        File.WriteAllText(Path.Combine(profile, "firstrun.done"), "1");
        // An existing profile that already accepted the End User License Agreement, so Ayn does not stop on the
        // one-time agreement screen first. (Version 2.1 is the agreement shipped with 1.1.1.)
        string settings = Path.Combine(profile, "settings");
        Directory.CreateDirectory(settings);
        File.WriteAllText(Path.Combine(settings, "app_preferences.json"), "{\"EulaAcceptedVersion\":\"2.1\"}");
    }

    public void Dispose()
    {
        try { _app?.Close(); } catch { }
        try { _app?.Dispose(); } catch { }
        _automation.Dispose();
        try { Directory.Delete(_dataDir, recursive: true); } catch { }
    }

    private static string ExePath()
    {
        string env = Environment.GetEnvironmentVariable("AYN_EXE");
        if (!string.IsNullOrWhiteSpace(env)) return env;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SabrWare", "Ayn", "Ayn.exe");
    }

    private void LaunchSettings()
    {
        var psi = new ProcessStartInfo(ExePath(), "settings") { UseShellExecute = false };
        psi.Environment["AYN_DATA_DIR"] = _dataDir;
        _app = Application.Launch(psi);
    }

    /// <summary>The Settings window: the top-level window of this app that contains the sidebar.</summary>
    private Window WaitSettings(string marker, int timeoutMs = 30000)
    {
        var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < until)
        {
            foreach (var w in _app.GetAllTopLevelWindows(_automation))
            {
                if (ByName(w, marker).Length > 0) return w;
            }
            System.Threading.Thread.Sleep(400);
        }
        throw new TimeoutException("Settings window did not show '" + marker + "'");
    }

    private static AutomationElement[] ByName(AutomationElement root, string name)
    {
        var condition = new PropertyCondition(root.Automation.PropertyLibrary.Element.Name, name);
        return root.FindAllDescendants(condition);
    }

    private static bool HasName(AutomationElement root, string name) => ByName(root, name).Length > 0;

    private static void Activate(AutomationElement el)
    {
        var button = el.AsButton();
        if (button != null) button.Invoke();
        else el.Click();
    }

    [Fact]
    public void Appearance_offers_four_themes_without_glass()
    {
        LaunchSettings();
        var settings = WaitSettings("Appearance");

        var nav = ByName(settings, "Appearance").First();
        Activate(nav);
        System.Threading.Thread.Sleep(900);

        Assert.True(HasName(settings, "Pure Black"), "Pure Black theme card is missing");
        Assert.True(HasName(settings, "Ember Dark"), "Ember Dark theme card is missing");
        Assert.True(HasName(settings, "Vivid"), "Vivid theme card is missing");
        Assert.True(HasName(settings, "White"), "White theme card is missing");
        Assert.False(HasName(settings, "Glass"), "The removed Glass theme card is still shown");
    }

    [Fact]
    public void Salat_page_shows_its_own_description_not_breaks_and_meals()
    {
        LaunchSettings();
        var settings = WaitSettings("Salat Times");

        Activate(ByName(settings, "Salat Times").First());
        System.Threading.Thread.Sleep(900);

        Assert.True(HasName(settings, "Prayer times, calculation method, and location"), "Salat Times page description is missing");
        Assert.False(HasName(settings, "Rest nudges and meal reminders"), "Salat page shows the Breaks & Meals description");
    }

    [Fact]
    public void Mail_page_has_a_visible_App_Password_input()
    {
        LaunchSettings();
        var settings = WaitSettings("Mail");

        Activate(ByName(settings, "Mail").First());
        System.Threading.Thread.Sleep(900);

        Assert.True(HasName(settings, "16-character App Password"), "The App Password field has no visible placeholder, so it looks missing");
    }

    [Fact]
    public void Jumuah_time_box_saves_a_time_rejects_nonsense_and_can_be_cleared()
    {
        LaunchSettings();
        var settings = WaitSettings("Salat Times");
        Activate(ByName(settings, "Salat Times").First());
        System.Threading.Thread.Sleep(900);

        // The first text box and Save button below the "Jumu'ah time" label belong to that row.
        var all = settings.FindAllDescendants().ToList();
        int label = all.FindIndex(e => e.Properties.Name.ValueOrDefault == "Jumu'ah time");
        Assert.True(label >= 0, "The Jumu'ah time row is missing");
        var box = all.Skip(label).First(e => e.Properties.ControlType.ValueOrDefault == FlaUI.Core.Definitions.ControlType.Edit);
        var save = all.Skip(label).First(e => e.Properties.ControlType.ValueOrDefault == FlaUI.Core.Definitions.ControlType.Button
            && e.Properties.Name.ValueOrDefault == "Save");

        void Enter(string text)
        {
            box.Patterns.Value.Pattern.SetValue(text);
            Activate(save);
            System.Threading.Thread.Sleep(400);
        }

        Enter("13:30");
        Assert.True(HasName(settings, "Saved."));
        Enter("half one");
        Assert.True(HasName(settings, "Use 24-hour time, for example 12:30."));
        Enter("");
        Assert.True(HasName(settings, "Saved. Using the calculated time."));

    }
}
