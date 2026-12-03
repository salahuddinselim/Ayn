using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Ayn.Agent.Inference;
using Ayn.Agent.Processes;
using Xunit;

namespace Ayn.Tests;

// Every child program Ayn starts must pass AynProcessWrapper's checks: allowed folder, no links, bounded output,
// timeout with a process-tree kill, and no secret-looking environment variables. These tests run real child
// processes (a copy of cmd.exe renamed into a test folder), so they cover the actual start path.
public sealed class AynProcessWrapperTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ayn-proc-" + Guid.NewGuid().ToString("N"));
    private readonly string _root;
    private readonly string _tool;

    public AynProcessWrapperTests()
    {
        _root = Path.Combine(_dir, "allowed");
        Directory.CreateDirectory(_root);
        _tool = Path.Combine(_root, "tool.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), _tool);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void RejectsExecutableOutsideAllowedRoot()
    {
        string system = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        Assert.Throws<ProcessRejectedException>(() => AynProcessWrapper.ValidateExecutable(system, new[] { _root }));
    }

    [Fact]
    public void RejectsPathTraversalOutOfRoot()
    {
        string sneaky = Path.Combine(_root, "..", "tool.exe");
        File.Copy(_tool, Path.Combine(_dir, "tool.exe"), overwrite: true);
        Assert.Throws<ProcessRejectedException>(() => AynProcessWrapper.ValidateExecutable(sneaky, new[] { _root }));
    }

    [Fact]
    public void RejectsSiblingFolderThatOnlySharesThePrefix()
    {
        string sibling = _root + "2";
        Directory.CreateDirectory(sibling);
        try
        {
            string copy = Path.Combine(sibling, "tool.exe");
            File.Copy(_tool, copy, overwrite: true);
            Assert.Throws<ProcessRejectedException>(() => AynProcessWrapper.ValidateExecutable(copy, new[] { _root }));
        }
        finally
        {
            Directory.Delete(sibling, recursive: true);
        }
    }

    [Fact]
    public void RejectsNonExecutableMissingFileAndEmptyRootList()
    {
        string text = Path.Combine(_root, "notes.txt");
        File.WriteAllText(text, "x");
        Assert.Throws<ProcessRejectedException>(() => AynProcessWrapper.ValidateExecutable(text, new[] { _root }));
        Assert.Throws<ProcessRejectedException>(() => AynProcessWrapper.ValidateExecutable(Path.Combine(_root, "missing.exe"), new[] { _root }));
        Assert.Throws<ProcessRejectedException>(() => AynProcessWrapper.ValidateExecutable(_tool, Array.Empty<string>()));
    }

    [Fact]
    public void RunsProgramInsideRootAndCapturesOutput()
    {
        AynProcessResult result = AynProcessWrapper.Run(
            _tool, new[] { _root }, new[] { "/c", "echo", "hello-from-tool" }, null, TimeSpan.FromSeconds(20));

        Assert.True(result.Succeeded);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("hello-from-tool", result.Stdout);
        Assert.False(result.OutputTruncated);
    }

    [Fact]
    public void TimeoutKillsTheProcess()
    {
        var clock = Stopwatch.StartNew();
        AynProcessResult result = AynProcessWrapper.Run(
            _tool, new[] { _root }, new[] { "/c", "ping", "-n", "60", "127.0.0.1" }, null, TimeSpan.FromMilliseconds(800));
        clock.Stop();

        Assert.True(result.TimedOut);
        Assert.Null(result.ExitCode);
        Assert.False(result.Succeeded);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15), "the wrapper should return soon after the timeout");
    }

    [Fact]
    public void OutputIsBoundedAndMarkedTruncated()
    {
        AynProcessResult result = AynProcessWrapper.Run(
            _tool,
            new[] { _root },
            new[] { "/c", "for /L %i in (1,1,5000) do @echo 0123456789012345678901234567890123456789" },
            null,
            TimeSpan.FromSeconds(30),
            maxOutputChars: 2000);

        Assert.True(result.OutputTruncated);
        Assert.True(result.Stdout.Length <= 2000, "captured output must stay under the limit");
        Assert.True(result.Stdout.Length > 0);
    }

    [Fact]
    public void RejectsArgumentsWithLineBreaksOrNul()
    {
        Assert.Throws<ProcessRejectedException>(() => AynProcessWrapper.ValidateArguments(new[] { "a\nb" }));
        Assert.Throws<ProcessRejectedException>(() => AynProcessWrapper.ValidateArguments(new[] { "a\0b" }));
        Assert.Throws<ProcessRejectedException>(() => AynProcessWrapper.ValidateArguments(new[] { new string('x', AynProcessWrapper.MaxArgumentLength + 1) }));
        AynProcessWrapper.ValidateArguments(new[] { "--path=C:\\Program Files\\x", "-v", "bn" });
    }

    [Theory]
    [InlineData("OPENAI_API_KEY", true)]
    [InlineData("GITHUB_TOKEN", true)]
    [InlineData("AYN_CLIENT_SECRET", true)]
    [InlineData("DB_PASSWORD", true)]
    [InlineData("PATH", false)]
    [InlineData("USERPROFILE", false)]
    [InlineData("TEMP", false)]
    public void RecognisesSecretLikeVariableNames(string name, bool expected)
    {
        Assert.Equal(expected, AynProcessWrapper.IsSensitiveVariable(name));
    }

    [Fact]
    public void ChildDoesNotInheritSecretEnvironmentVariables()
    {
        const string secretName = "AYN_TEST_API_KEY";
        const string plainName = "AYN_TEST_PLAIN_SETTING";
        Environment.SetEnvironmentVariable(secretName, "super-secret-value");
        Environment.SetEnvironmentVariable(plainName, "visible-value");
        try
        {
            AynProcessResult result = AynProcessWrapper.Run(
                _tool, new[] { _root }, new[] { "/c", "set AYN_TEST_" }, null, TimeSpan.FromSeconds(20));

            Assert.DoesNotContain("super-secret-value", result.Stdout);
            Assert.DoesNotContain(secretName, result.Stdout);
            Assert.Contains(plainName + "=visible-value", result.Stdout);
        }
        finally
        {
            Environment.SetEnvironmentVariable(secretName, null);
            Environment.SetEnvironmentVariable(plainName, null);
        }
    }

    [Fact]
    public void PrepareStartInfoValidatesAndCleansEnvironment()
    {
        var startInfo = new ProcessStartInfo(_tool) { UseShellExecute = true };
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("echo");
        startInfo.Environment["AYN_TEST_SECRET"] = "x";
        startInfo.Environment["AYN_TEST_KEEP"] = "y";

        AynProcessWrapper.PrepareStartInfo(startInfo, new[] { _root });

        Assert.False(startInfo.UseShellExecute);
        Assert.Equal(Path.GetFullPath(_tool), startInfo.FileName);
        Assert.False(startInfo.Environment.ContainsKey("AYN_TEST_SECRET"));
        Assert.True(startInfo.Environment.ContainsKey("AYN_TEST_KEEP"));
    }

    [Fact]
    public void PrepareStartInfoRejectsProgramOutsideRoot()
    {
        var startInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"));
        Assert.Throws<ProcessRejectedException>(() => AynProcessWrapper.PrepareStartInfo(startInfo, new[] { _root }));
    }

    [Fact]
    public void ZipArchiveCannotWriteOutsideItsFolder()
    {
        // A "zip slip" archive: one entry tries to climb out of the destination folder.
        string archive = Path.Combine(_dir, "evil.zip");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("../escaped.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("should not be written");
        }

        string destination = Path.Combine(_dir, "staging");
        Directory.CreateDirectory(destination);

        Assert.ThrowsAny<Exception>(() => ZipSafety.ExtractSafely(archive, destination));
        Assert.False(File.Exists(Path.Combine(_dir, "escaped.txt")));
    }

    [Fact]
    public void BundledLlamaServerPassesTheWrapperChecksAndRuns()
    {
        // The real pinned llama.cpp server (build 12927) from the repository runtime folder. The build needs this folder,
        // so a missing file is a failure, not a skip.
        string? exe = FindBundledLlamaServer();
        Assert.True(exe is not null, "src\\Ayn\\runtime\\llama.cpp\\llama-server.exe is missing; run tools\\fetch-llama-runtime.ps1.");
        string folder = Path.GetDirectoryName(exe!)!;

        var startInfo = new ProcessStartInfo(exe!);
        AynProcessWrapper.PrepareStartInfo(startInfo, new[] { folder });
        Assert.Equal(Path.GetFullPath(exe!), startInfo.FileName);
        Assert.False(startInfo.UseShellExecute);

        AynProcessResult result = AynProcessWrapper.Run(exe!, new[] { folder }, new[] { "--version" }, null, TimeSpan.FromSeconds(30));
        Assert.True(result.Succeeded);
        Assert.Contains("12927", result.Stdout + result.Stderr);
    }

    private static string? FindBundledLlamaServer()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "src", "Ayn", "runtime", "llama.cpp", "llama-server.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    [Fact]
    public void InferenceServerIsOnlyEverBoundToLoopback()
    {
        var args = InferenceRuntimeManager.BuildArguments("C:\\models\\m.gguf", 40123, 2048, 4);
        int host = args.ToList().IndexOf("--host");
        Assert.True(host >= 0);
        Assert.Equal("127.0.0.1", args[host + 1]);
        Assert.DoesNotContain("0.0.0.0", args);
    }
}
