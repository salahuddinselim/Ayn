using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Ayn.Agent.Models;
using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>The Bangla voice: its model entry, the checksums of the files Ayn ships, the sentence rules and the phoneme program.</summary>
public class BanglaVoiceTests
{
    private const string ModelCardSha256 = "f3080233715cf22ebf519cfc1f81a8ebe4c937c0cdce0285b2cf51998c64eabb";

    [Fact]
    public void BanglaModel_IsInTheCatalogue_WithItsPinnedChecksum()
    {
        var model = SpeechCatalog.BanglaVoice;
        Assert.Contains(model, AiModelCatalog.Everything);
        Assert.True(ModelInstaller.IsAllowedUrl(model.Url));
        Assert.Equal(ModelCardSha256, model.Sha256Hex);
        Assert.Equal(8_643_037L, model.ExpectedBytes);
        Assert.True(ModelFiles.IsSha256Hex(model.Sha256Hex));
    }

    [Fact]
    public async System.Threading.Tasks.Task BanglaModel_CannotDownloadWithoutConsent()
    {
        await Assert.ThrowsAsync<ConsentRequiredException>(() =>
            ModelDownloads.StartAsync(SpeechCatalog.BanglaVoice, DownloadConsent.Given("some-other-model")));
    }

    [Fact]
    public void ShippedFiles_MatchTheirPinnedChecksums()
    {
        var files = new[]
        {
            (Path.Combine(AppContext.BaseDirectory, "bangla-voice", "inventory.json"), BanglaVoice.InventorySha256),
            (Path.Combine(AppContext.BaseDirectory, "bangla-voice", "lexicon.json"), BanglaVoice.LexiconSha256),
            (BanglaVoice.EspeakExe, BanglaVoice.EspeakExeSha256),
            (Path.Combine(BanglaVoice.EspeakFolder, "libespeak-ng.dll"), BanglaVoice.EspeakDllSha256),
        };
        foreach (var (path, expected) in files)
        {
            var actual = ModelFiles.Sha256HexAsync(path, CancellationToken.None).GetAwaiter().GetResult();
            Assert.Equal(expected, actual, ignoreCase: true);
        }
    }

    [Fact]
    public void VoiceFor_MaleIsBM_AnythingElseIsBF()
    {
        Assert.Equal("BM", BanglaVoice.VoiceFor("male"));
        Assert.Equal("BF", BanglaVoice.VoiceFor("female"));
        Assert.Equal("BF", BanglaVoice.VoiceFor(""));
    }

    [Fact]
    public void SplitSentences_SplitsAfterEachSentenceEnding()
    {
        var sentences = BanglaVoice.SplitSentences("আমি ভালো আছি। আপনি কেমন আছেন  Hello! How are you?");

        Assert.Equal(new[] { "আমি ভালো আছি।", "আপনি কেমন আছেন Hello!", "How are you?" }, sentences);
    }

    [Fact]
    public void SplitSentences_EmptyText_GivesNoSentences()
    {
        Assert.Empty(BanglaVoice.SplitSentences("   "));
    }

    [Fact]
    public void EspeakProgram_PhonemizesBengali_OutOfProcess()
    {
        var output = EspeakNgRunner.Phonemize(BanglaVoice.EspeakExe, BanglaVoice.EspeakFolder, BanglaVoice.EspeakDataFolder, "bn", "আমি ভালো আছি\n");

        Assert.Equal("ˌa_m_i bʰ_ˈa_l_o ˈa_tʃʰ_i", output.Trim());
    }

    [Fact]
    public void EspeakProgram_MissingFile_FailsWithoutHanging()
    {
        Assert.ThrowsAny<Exception>(() => EspeakNgRunner.Phonemize(
            Path.Combine(AppContext.BaseDirectory, "no-such-folder", "espeak-ng.exe"), BanglaVoice.EspeakFolder, BanglaVoice.EspeakDataFolder, "bn", "আমি"));
    }

    // The phoneme runner only starts a program from its own folder, so these tests run a copy of cmd.exe placed in a
    // temporary folder. Running the system cmd.exe directly must be refused (see the last test).
    private static string CmdCopy(string folder)
    {
        Directory.CreateDirectory(folder);
        string copy = Path.Combine(folder, "phoneme-stub.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), copy, overwrite: true);
        return copy;
    }

    [Fact]
    public void EspeakProgram_RunningTooLong_IsKilledAtTheTimeout()
    {
        string folder = Path.Combine(Path.GetTempPath(), "ayn-espeak-timeout-" + Guid.NewGuid().ToString("N"));
        try
        {
            string exe = CmdCopy(folder);
            var clock = Stopwatch.StartNew();
            Assert.Throws<TimeoutException>(() => EspeakNgRunner.RunProcess(
                exe, folder, new[] { "/c", "ping", "-n", "30", "127.0.0.1" }, "", TimeSpan.FromSeconds(1)));
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15), "The child should be killed at the timeout, not wait for it to finish.");
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    [Fact]
    public void EspeakProgram_ErrorExit_IsReported()
    {
        string folder = Path.Combine(Path.GetTempPath(), "ayn-espeak-exit-" + Guid.NewGuid().ToString("N"));
        try
        {
            string exe = CmdCopy(folder);
            var error = Assert.Throws<InvalidOperationException>(() => EspeakNgRunner.RunProcess(
                exe, folder, new[] { "/c", "exit", "3" }, "", TimeSpan.FromSeconds(10)));
            Assert.Contains("exit code 3", error.Message);
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    [Fact]
    public void EspeakProgram_SystemProgramOutsideItsFolder_IsRefused()
    {
        // Even with a root that exists, a program outside it (here the system folder) must not start.
        string root = Path.Combine(Path.GetTempPath(), "ayn-espeak-root-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Assert.Throws<Ayn.Agent.Processes.ProcessRejectedException>(() => EspeakNgRunner.RunProcess(
                Path.Combine(Environment.SystemDirectory, "cmd.exe"), root, new[] { "/c", "echo", "hi" }, "", TimeSpan.FromSeconds(10)));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task PlaybackPath_PlaysSilence_AndFinishes()
    {
        // A tenth of a second of silence: exercises the audio output without making a sound.
        var silence = new float[BanglaVoice.SampleRate / 10];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await BanglaVoice.PlayAsync(silence, cts.Token);
    }
}
