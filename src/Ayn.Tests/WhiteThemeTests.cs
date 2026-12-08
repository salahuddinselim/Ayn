using System.Linq;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Theme;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// The White appearance (id "Silver"): white panels, near-black text that reads on white, and theme brushes that stay
/// live so switching themes recolours everything.
/// </summary>
public class WhiteThemeTests
{
    private static double Contrast(Color a, Color b)
    {
        double la = ThemeTokens.Luminance(a), lb = ThemeTokens.Luminance(b);
        return (System.Math.Max(la, lb) + 0.05) / (System.Math.Min(la, lb) + 0.05);
    }

    [Fact]
    public void White_IsWhite_WithReadableText()
    {
        StaTestThread.Run(() =>
        {
            ThemeTokens.Apply(ThemeIdRules.Silver, animate: false);
            try
            {
                Assert.Equal("White", ThemeTokens.Current.DisplayName);
                Assert.True(ThemeTokens.Current.IsLight);
                Assert.Equal(Colors.White, ThemeTokens.Target(ThemeTokens.Bg));
                Assert.Equal(Colors.White, ThemeTokens.Target(ThemeTokens.Surface));
                foreach (var (name, brush, min) in new[]
                {
                    ("Text", ThemeTokens.Text, 4.5), ("Text2", ThemeTokens.Text2, 4.5), ("Text3", ThemeTokens.Text3, 4.5),
                    ("IconMuted", ThemeTokens.IconMuted, 4.5), ("TextDisabled", ThemeTokens.TextDisabled, 3.0),
                    ("Danger", ThemeTokens.Danger, 4.5), ("Success", ThemeTokens.Success, 4.5),
                    ("Warning", ThemeTokens.Warning, 4.5), ("Info", ThemeTokens.Info, 4.5),
                })
                {
                    var ratio = Contrast(ThemeTokens.Target(brush), Colors.White);
                    Assert.True(ratio >= min, $"{name} is {ratio:0.00}:1 on white, below {min}:1");
                }
            }
            finally
            {
                ThemeTokens.Apply(ThemeIdRules.PureBlack, animate: false);
            }
        });
    }

    [Fact]
    public void GlassIsGone_AndASavedGlassOpensAsWhite()
    {
        Assert.DoesNotContain("Glass", ThemeIdRules.Listed);
        Assert.Equal(ThemeIdRules.Silver, ThemeIdRules.Normalize("Glass"));
        // ThemeTokens creates WPF brushes, so it is first touched on the shared STA thread like every other UI test.
        StaTestThread.Run(() => Assert.DoesNotContain("Glass", ThemeTokens.Ids));
    }

    [Fact]
    public void BreaksAndSalatButtonStyles_DoNotFreezeThemeBrushes()
    {
        StaTestThread.Run(() =>
        {
            // SurfaceStyle used to put the shared theme brushes straight into a Style; sealing it froze them, so a later
            // switch to White left white text on white.
            var make = typeof(WindowsBuddy.Tools.Personal.BreaksTool).GetMethod("ActionButton",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(make);
            var button = (System.Windows.Controls.Button)make.Invoke(null, new object[] { "Start", (System.Action)(() => { }), true });
            button.Measure(new System.Windows.Size(200, 40));
            button.Arrange(new System.Windows.Rect(0, 0, 200, 40));
            button.UpdateLayout();
            Assert.Equal(0, ThemeTokens.FrozenTokenCount);
        });
    }
}
