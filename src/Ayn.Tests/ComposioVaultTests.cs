using System;
using System.IO;
using WindowsBuddy.Extras;
using Xunit;

namespace Ayn.Tests;

public class ComposioVaultTests
{
    private static string TempVault()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ayn-vault-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "vault.dat");
    }

    [Fact]
    public void ComposioKey_RoundTripsThroughTheEncryptedVault()
    {
        var path = TempVault();
        var vault = new CredentialVaultService(path);
        vault.SetComposioKey("  comp_test_key_1234567890  ");

        var reloaded = new CredentialVaultService(path);
        Assert.Equal("comp_test_key_1234567890", reloaded.Data.ComposioApiKey);
        Assert.True(reloaded.Data.HasComposio);

        // The file on disk must not contain the key in plain text.
        var raw = File.ReadAllBytes(path);
        var text = System.Text.Encoding.UTF8.GetString(raw);
        Assert.DoesNotContain("comp_test_key", text);
    }

    [Fact]
    public void ComposioKey_ClearRemovesIt()
    {
        var path = TempVault();
        var vault = new CredentialVaultService(path);
        vault.SetComposioKey("comp_test_key_1234567890");
        vault.ClearComposioKey();
        Assert.False(new CredentialVaultService(path).Data.HasComposio);
    }

    [Fact]
    public void ComposioKey_RejectsAnObviouslyShortKey()
    {
        var vault = new CredentialVaultService(TempVault());
        Assert.Throws<ArgumentException>(() => vault.SetComposioKey("abc"));
    }

    [Fact]
    public void ComposioStatus_SaysQuickModeWorksWhenNoKeyIsSaved()
    {
        Assert.Equal("Not set. Quick Mode works without it.", CredentialVaultService.ComposioStatus(new CredentialVault()));
        Assert.Equal("Not set. Quick Mode works without it.", CredentialVaultService.ComposioStatus(null));
    }

    [Fact]
    public void ComposioStatus_ShowsOnlyTheMaskedKeyWhenSaved()
    {
        var vault = new CredentialVault { ComposioApiKey = "comp_test_key_1234567890" };
        var status = CredentialVaultService.ComposioStatus(vault);
        Assert.Equal("Saved · ••••7890", status);
        Assert.DoesNotContain("comp_test_key", status);
    }

    [Fact]
    public void MaskKey_ShowsOnlyTheLastFourCharacters()
    {
        Assert.Equal("••••7890", CredentialVaultService.MaskKey("comp_test_key_1234567890"));
        Assert.Equal("", CredentialVaultService.MaskKey("   "));
    }
}
