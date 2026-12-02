using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Ayn.Agent.Inference;
using Ayn.Agent.Models;
using WindowsBuddy.Extras;
using WindowsBuddy.Extras.AiModels;

namespace WindowsBuddy.UI.Settings;

/// <summary>
/// The Graphics section of AI Models: the detected GPU, the backend in use and why, the user's choice, and the consent-gated
/// install, check and remove actions for the CUDA and Vulkan runtimes. All wording comes from GraphicsStatusBuilder.
/// </summary>
internal static class GraphicsSettings
{
    public static UIElement Build()
    {
        var gpu = new TextBlock();
        var vram = new TextBlock();
        var driver = new TextBlock();
        var runtimes = new TextBlock();
        var active = new TextBlock();
        var why = new TextBlock();
        var warning = new TextBlock();
        var progress = new TextBlock();
        foreach (var t in new[] { gpu, vram, driver, runtimes, active, why, warning, progress })
        {
            t.TextWrapping = TextWrapping.Wrap;
            t.FontSize = 12.0;
            t.Foreground = SettingsTheme.TextSecondary;
        }
        warning.Foreground = SettingsTheme.TextPrimary;

        var cuda = new SButton("Download CUDA runtime (about 730 MB)");
        var vulkan = new SButton("Download Vulkan runtime (36 MB)");
        var checkCuda = new SButton("Check CUDA");
        var checkVulkan = new SButton("Check Vulkan");
        var removeCuda = new SButton("Remove CUDA");
        var removeVulkan = new SButton("Remove Vulkan");

        void Refresh()
        {
            var inputs = AppInference.CurrentInputs();
            var decision = AppInference.Decide();
            var runtime = AppInference.Runtime;
            var status = GraphicsStatusBuilder.Build(inputs, decision, runtime.ActiveBackend, runtime.FallbackReason,
                runtime.State, runtime.LastError);
            gpu.Text = "GPU: " + status.Gpu;
            vram.Text = "Video memory: " + status.Vram;
            driver.Text = "Driver: " + status.Driver;
            runtimes.Text = "Runtimes: " + status.Runtimes;
            active.Text = "Backend: " + status.Active;
            why.Text = "Why: " + status.Why;
            warning.Text = status.Warning ?? "";
            warning.Visibility = status.Warning == null ? Visibility.Collapsed : Visibility.Visible;

            cuda.IsEnabled = !status.CudaInstalled;
            removeCuda.IsEnabled = status.CudaInstalled;
            checkCuda.IsEnabled = status.CudaInstalled;
            vulkan.IsEnabled = !status.VulkanInstalled;
            removeVulkan.IsEnabled = status.VulkanInstalled;
            checkVulkan.IsEnabled = status.VulkanInstalled;
        }

        var choice = SUI.SegmentedRow(
            "Graphics backend",
            "Auto uses the GPU when its runtime is installed and the model fits. CPU never uses the GPU.",
            new[] { "Auto", "CPU", "CUDA", "Vulkan" },
            new[] { "auto", "cpu", "cuda", "vulkan" },
            AynExtrasService.Instance.Config.InferenceBackend ?? "auto",
            delegate(string key)
            {
                AynExtrasService.Instance.Config.InferenceBackend = key;
                AynExtrasService.Instance.Config.Save();
                AppInference.InvalidateDecision();
                Refresh();
            });

        cuda.Click += async delegate { await InstallAsync(RuntimeBackend.Cuda, cuda, progress, Refresh); };
        vulkan.Click += async delegate { await InstallAsync(RuntimeBackend.Vulkan, vulkan, progress, Refresh); };
        checkCuda.Click += delegate { Check(RuntimeBackend.Cuda, progress, Refresh); };
        checkVulkan.Click += delegate { Check(RuntimeBackend.Vulkan, progress, Refresh); };
        removeCuda.Click += delegate { Remove(RuntimeBackend.Cuda, progress, Refresh); };
        removeVulkan.Click += delegate { Remove(RuntimeBackend.Vulkan, progress, Refresh); };

        // Keep the status current while the page is open: a background load can change the backend in use.
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += delegate { Refresh(); };
        timer.Start();

        Refresh();
        var stack = new StackPanel();
        stack.Children.Add(SUI.Group(
            SUI.Row("Hardware", "The graphics card this PC reports", gpu),
            SUI.Row("", "", vram),
            SUI.Row("", "", driver),
            SUI.Row("Runtimes", "The GPU builds that are downloaded", runtimes),
            SUI.Row("In use", "The backend that runs the model", active),
            SUI.Row("Why", "The plain reason for this choice", why),
            SUI.Row("Notice", "", warning),
            choice));
        stack.Children.Add(SUI.Group(
            SUI.Row("CUDA runtime", "For NVIDIA GPUs. Downloaded only after you confirm. Checked against a fixed SHA-256.",
                SUI.ButtonBar(cuda, checkCuda, removeCuda)),
            SUI.Row("Vulkan runtime", "For other GPUs and NVIDIA. Downloaded only after you confirm. Checked against a fixed SHA-256.",
                SUI.ButtonBar(vulkan, checkVulkan, removeVulkan)),
            SUI.Row("Progress", "", progress)));
        stack.Unloaded += delegate { timer.Stop(); };
        return stack;
    }

    private static async Task InstallAsync(RuntimeBackend backend, SButton button, TextBlock progress, Action refresh)
    {
        var consent = ConfirmRuntime(Window.GetWindow(button), backend);
        if (consent == null) return;
        button.IsEnabled = false;
        progress.Text = "Downloading the " + GraphicsStatusBuilder.Name(backend) + " runtime…";
        try
        {
            await RuntimePackageInstaller.InstallAsync(backend, consent, AppInference.PackagesFolder, AppInference.BackendFolder(backend),
                new Progress<DownloadProgress>(p =>
                {
                    if (p.Total > 0) progress.Text = "Downloading " + (int)(100.0 * p.Received / p.Total) + "%";
                }),
                CancellationToken.None);
            progress.Text = GraphicsStatusBuilder.Name(backend) + " runtime installed and checked.";
        }
        catch (Exception ex)
        {
            progress.Text = DownloadDiagnostics.Describe(ex);
            VoiceLog.Error("Runtime install failed (" + backend + ")", ex);
        }
        finally
        {
            AppInference.InvalidateDecision();
            button.IsEnabled = true;
            refresh();
        }
    }

    private static void Check(RuntimeBackend backend, TextBlock progress, Action refresh)
    {
        var folder = AppInference.BackendFolder(backend);
        bool ok = RuntimePackageInstaller.IsInstalled(folder);
        bool cudaRuntime = backend != RuntimeBackend.Cuda
            || System.IO.Directory.EnumerateFiles(folder, "cudart64_*.dll").Any();
        progress.Text = ok && cudaRuntime
            ? GraphicsStatusBuilder.Name(backend) + " runtime is complete."
            : GraphicsStatusBuilder.Name(backend) + " runtime is incomplete. Remove it and download it again.";
        refresh();
    }

    private static void Remove(RuntimeBackend backend, TextBlock progress, Action refresh)
    {
        bool yes = SUI.Confirm(Window.GetWindow(progress), "Remove the " + GraphicsStatusBuilder.Name(backend) + " runtime?",
            "Its files are deleted from this PC. The CPU runtime is not affected. You can download it again later.",
            "Remove", danger: true);
        if (!yes) return;
        try
        {
            AppInference.Runtime.UnloadAsync().GetAwaiter().GetResult();
            RuntimePackageInstaller.Remove(backend, AppInference.BackendFolder(backend));
            progress.Text = GraphicsStatusBuilder.Name(backend) + " runtime removed.";
            AppInference.InvalidateDecision();
        }
        catch (Exception ex)
        {
            progress.Text = "Could not remove it: " + ex.Message;
        }
        refresh();
    }

    private static DownloadConsent? ConfirmRuntime(Window owner, RuntimeBackend backend)
    {
        var size = RuntimePackages.For(backend).Sum(p => p.ExpectedBytes) / 1048576;
        bool yes = SUI.Confirm(owner, "Download the " + GraphicsStatusBuilder.Name(backend) + " runtime?",
            "About " + size + " MB from github.com (llama.cpp " + RuntimePackages.Release + "). It is checked against a fixed SHA-256 "
            + "and kept in Ayn's data folder. The archives are deleted after a successful install.",
            "Download", danger: false);
        return yes ? DownloadConsent.Given(RuntimePackageInstaller.ConsentId(backend)) : null;
    }
}
