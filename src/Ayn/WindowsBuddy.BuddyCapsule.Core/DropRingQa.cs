using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Threading;
using WindowsBuddy.Services;
using WindowsBuddy.Tools;
using WindowsBuddy.Tools.Drop;

namespace WindowsBuddy.BuddyCapsule.Core;

/// <summary>
/// QA only. Runs the real Drop receive path N times on loopback: opens the Drop tab, starts a receive session,
/// uploads a file to the session's own address, and waits for it to finish. Odd transfers collapse the notch
/// first, which ends the previous session by design, then reopen it before a fresh session starts.
/// Modes (third argument): "http" (default, uploads from this process), "curl" (uploads with curl.exe, so
/// no HttpClient lives in the measured process), "none" (session start and teardown only, no upload).
/// Started only by the explicit `drop-ring-qa` command. Files go to a temporary folder, never Downloads.
/// </summary>
public static class DropRingQa
{
    private const int DefaultTransfers = 20;
    private const int FileBytes = 256 * 1024;
    private const long PrivateGrowthToleranceKb = 20L * 1024;

    public static int Run(CapsuleWindow win, string[] args)
    {
        int transfers = DefaultTransfers;
        if (args.Length > 1 && int.TryParse(args[1], out var parsed))
        {
            transfers = Math.Max(1, Math.Min(200, parsed));
        }
        string mode = args.Length > 2 ? args[2].ToLowerInvariant() : "http";
        if (mode != "http" && mode != "curl" && mode != "none" && mode != "idle-home" && mode != "idle-drop" && mode != "win2d-probe")
        {
            Console.WriteLine("DROP-RING-QA FAILED: unknown mode '" + mode + "' (use http, curl, none, idle-home, idle-drop or win2d-probe)");
            return 1;
        }

        var registry = ToolRegistry.Instance;
        registry.GetTool("drop").IsEnabled = true;
        if (mode == "win2d-probe")
        {
            // Diagnostic: creates only the Win2D device the edge-light path builder uses, to measure its share of the one-time cost.
            ResourceMetrics.Sample probeBefore = ResourceMetrics.Take(fullGc: true);
            var device = new Microsoft.Graphics.Canvas.CanvasDevice();
            Pump(500);
            ResourceMetrics.Sample probeAfter = ResourceMetrics.Take(fullGc: true);
            Console.WriteLine("DROP-RING-QA: win2d-probe private " + (probeBefore.PrivateKb / 1024) + " MB -> " + (probeAfter.PrivateKb / 1024) + " MB after one CanvasDevice (handles " + probeBefore.Handles + " -> " + probeAfter.Handles + ")");
            device.Dispose();
            return 0;
        }
        if (mode.StartsWith("idle-", StringComparison.Ordinal))
        {
            return RunIdle(win, mode == "idle-drop" ? "drop" : "home", transfers);
        }
        ToolRouter.Instance.RouteTo("drop");
        Pump(800);
        if (!(registry.GetTool("drop") is DropTool drop))
        {
            Console.WriteLine("DROP-RING-QA FAILED: the Drop tool is not available");
            return 1;
        }

        string previousFolder = AppPreferences.Instance.DropSaveFolder;
        string saveFolder = Path.Combine(Path.GetTempPath(), "ayn-drop-ring-qa-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(saveFolder);
        AppPreferences.Instance.DropSaveFolder = saveFolder;

        Console.WriteLine("DROP-RING-QA: " + transfers + " transfers of " + (FileBytes / 1024) + " KB, mode " + mode + "; odd transfers collapse the notch (ending the prior session) and reopen it before a fresh session. Save folder: " + saveFolder);
        ResourceMetrics.Sample baseline = ResourceMetrics.Take(fullGc: true);
        Console.WriteLine("  baseline     " + baseline.ToLine());
        Console.WriteLine("  per-transfer private MB / handles / GDI / managed MB (after GC)");

        int ok = 0;
        int failed = 0;
        ResourceMetrics.Sample peak = null;
        ResourceMetrics.Sample steadyState = null;
        var random = new Random(7);
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        for (int i = 0; i < transfers; i++)
        {
            // Leaving the Drop tab stops its session by design, so a transfer can only run while the notch is open.
            if (i % 2 == 1)
            {
                win.RequestCollapse("Drop ring QA");
                Pump(350);
            }
            win.RequestExpand("Drop ring QA");
            Pump(350);

            drop.QaStartReceive();
            bool ready = WaitUntil(() => drop.QaReadyUrl != null || IsFirewallStage(drop.QaStage), 15000);
            if (!ready || drop.QaReadyUrl == null)
            {
                failed++;
                string reason = IsFirewallStage(drop.QaStage)
                    ? "Windows Firewall has no enabled inbound allow rule for Ayn.exe on the Private profile, so Drop shows its firewall prep screen and waits for a click (stage " + drop.QaStage + ")"
                    : "the session never reported ready (stage " + drop.QaStage + ")";
                Console.WriteLine("  transfer " + (i + 1) + ": FAIL " + reason);
                if (IsFirewallStage(drop.QaStage))
                {
                    break;
                }
                continue;
            }

            if (mode != "none")
            {
                byte[] body = new byte[FileBytes];
                random.NextBytes(body);
                string name = "qa-transfer-" + (i + 1).ToString("D2") + ".bin";
                bool sent = mode == "curl"
                    ? UploadWithCurl(drop.QaReadyUrl, drop.QaPin, name, body, out string curlWhy)
                    : UploadWithHttp(client, drop.QaReadyUrl, drop.QaPin, name, body, out curlWhy);
                if (sent)
                {
                    ok++;
                }
                else
                {
                    failed++;
                    Console.WriteLine("  transfer " + (i + 1) + ": FAIL " + curlWhy);
                }
                Pump(1500);
            }
            else
            {
                ok++;
                Pump(500);
            }

            ResourceMetrics.Sample step = ResourceMetrics.Take(fullGc: true);
            if (i == 0)
            {
                // The notch's first open and the Win2D device are one-time costs, so growth is measured from here.
                steadyState = step;
            }
            Console.WriteLine("  after transfer " + (i + 1).ToString("D2") + " " + step.PrivateKb / 1024 + " MB / handles " + step.Handles + " / GDI " + step.Gdi + " / managed " + step.ManagedKb / 1024 + " MB / subs " + step.TotalSubscriptions);
            if (i == transfers / 2)
            {
                peak = ResourceMetrics.Take(fullGc: false);
                Console.WriteLine("  mid-run      " + peak.ToLine());
            }
        }

        Pump(2000);
        ResourceMetrics.Sample after = ResourceMetrics.Take(fullGc: true);
        Console.WriteLine("  after GC     " + after.ToLine());

        AppPreferences.Instance.DropSaveFolder = previousFolder;
        try { Directory.Delete(saveFolder, recursive: true); } catch { }
        win.RequestExpand("Drop ring QA");

        Console.WriteLine("RESULT transfers=" + transfers + " ok=" + ok + " failed=" + failed + " mode=" + mode);
        bool pass = true;
        Check(failed == 0 && ok == transfers, "every transfer completed with a success status (" + ok + "/" + transfers + ")", ref pass);
        Check(after.TotalSubscriptions <= baseline.TotalSubscriptions + 5, "event subscriptions return to baseline (" + baseline.TotalSubscriptions + " -> " + after.TotalSubscriptions + ")", ref pass);
        Check(ThemeCount(after) <= ThemeCount(baseline) + 5, "ThemeListeners return to baseline (" + ThemeCount(baseline) + " -> " + ThemeCount(after) + ")", ref pass);
        Check(after.RenderingHandlers <= baseline.RenderingHandlers + 1, "rendering handlers return to baseline (" + baseline.RenderingHandlers + " -> " + after.RenderingHandlers + ")", ref pass);
        Check(after.Gdi <= baseline.Gdi + 10, "GDI objects stay within tolerance (" + baseline.Gdi + " -> " + after.Gdi + ")", ref pass);
        // Private memory jumps once when the notch first opens (about 80-100 MB, one time, not released on collapse),
        // so the check measures growth after transfer 1 instead of the total from baseline.
        long steadyKb = steadyState?.PrivateKb ?? baseline.PrivateKb;
        Console.WriteLine("  private memory: baseline " + (baseline.PrivateKb / 1024) + " MB, after transfer 1 " + (steadyKb / 1024) + " MB, peak " + ((peak?.PrivateKb ?? 0) / 1024) + " MB, post-GC " + (after.PrivateKb / 1024) + " MB");
        Check(after.PrivateKb <= steadyKb + PrivateGrowthToleranceKb, "private memory grows no more than " + (PrivateGrowthToleranceKb / 1024) + " MB after transfer 1 (" + (steadyKb / 1024) + " -> " + (after.PrivateKb / 1024) + " MB)", ref pass);
        Console.WriteLine(pass ? "DROP-RING-QA PASSED" : "DROP-RING-QA FAILED");
        return pass ? 0 : 1;
    }

    /// <summary>
    /// Diagnostic only: expands and collapses the notch on a tab without starting any Drop session, so the
    /// memory cost of an open notch can be separated from the cost of a Drop session.
    /// </summary>
    private static int RunIdle(CapsuleWindow win, string tab, int cycles)
    {
        ToolRouter.Instance.RouteTo(tab);
        Pump(800);
        Console.WriteLine("DROP-RING-QA: idle notch cycles on tab " + tab + " (no Drop session), " + cycles + " cycles");
        ResourceMetrics.Sample baseline = ResourceMetrics.Take(fullGc: true);
        Console.WriteLine("  baseline     ws=" + (baseline.WorkingSetKb / 1024) + " MB private=" + (baseline.PrivateKb / 1024) + " MB handles=" + baseline.Handles + " GDI=" + baseline.Gdi + " subs=" + baseline.TotalSubscriptions);
        for (int i = 0; i < cycles; i++)
        {
            win.RequestCollapse("Drop ring QA idle");
            Pump(400);
            win.RequestExpand("Drop ring QA idle");
            Pump(400);
            ResourceMetrics.Sample step = ResourceMetrics.Take(fullGc: true);
            Console.WriteLine("  cycle " + (i + 1).ToString("D2") + " open private " + (step.PrivateKb / 1024) + " MB / handles " + step.Handles + " / GDI " + step.Gdi + " / subs " + step.TotalSubscriptions);
        }
        win.RequestCollapse("Drop ring QA idle");
        Pump(2000);
        ResourceMetrics.Sample closed = ResourceMetrics.Take(fullGc: true);
        Console.WriteLine("  collapsed    private " + (closed.PrivateKb / 1024) + " MB / handles " + closed.Handles + " / GDI " + closed.Gdi + " / subs " + closed.TotalSubscriptions);
        Console.WriteLine("RESULT idle tab=" + tab + " cycles=" + cycles);
        return 0;
    }

    private static bool UploadWithHttp(HttpClient client, string url, string pin, string name, byte[] body, out string why)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url + "upload") { Content = new ByteArrayContent(body) };
        request.Headers.Add("X-Name", Uri.EscapeDataString(name));
        if (!string.IsNullOrEmpty(pin))
        {
            request.Headers.Add("X-Pin", pin);
        }
        Task<HttpResponseMessage> send = client.SendAsync(request);
        if (!WaitUntil(() => send.IsCompleted, 90000))
        {
            why = "upload did not finish";
            return false;
        }
        if (send.IsFaulted || send.IsCanceled)
        {
            why = "upload failed: " + (send.IsFaulted ? send.Exception.GetBaseException().Message : "cancelled");
            return false;
        }
        using HttpResponseMessage response = send.Result;
        why = "HTTP " + (int)response.StatusCode;
        return response.IsSuccessStatusCode;
    }

    private static bool UploadWithCurl(string url, string pin, string name, byte[] body, out string why)
    {
        string file = Path.Combine(Path.GetTempPath(), "ayn-drop-qa-body-" + Guid.NewGuid().ToString("N") + ".bin");
        File.WriteAllBytes(file, body);
        try
        {
            var psi = new ProcessStartInfo("curl.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add("-sS");
            psi.ArgumentList.Add("-m");
            psi.ArgumentList.Add("60");
            psi.ArgumentList.Add("-X");
            psi.ArgumentList.Add("POST");
            psi.ArgumentList.Add("-H");
            psi.ArgumentList.Add("X-Name: " + Uri.EscapeDataString(name));
            if (!string.IsNullOrEmpty(pin))
            {
                psi.ArgumentList.Add("-H");
                psi.ArgumentList.Add("X-Pin: " + pin);
            }
            psi.ArgumentList.Add("--data-binary");
            psi.ArgumentList.Add("@" + file);
            psi.ArgumentList.Add("-o");
            psi.ArgumentList.Add("NUL");
            psi.ArgumentList.Add("-w");
            psi.ArgumentList.Add("%{http_code}");
            psi.ArgumentList.Add(url + "upload");
            using Process curl = Process.Start(psi);
            string code = curl.StandardOutput.ReadToEnd().Trim();
            string err = curl.StandardError.ReadToEnd().Trim();
            if (!curl.WaitForExit(90000))
            {
                try { curl.Kill(); } catch { }
                why = "curl did not finish";
                return false;
            }
            why = "HTTP " + code + (err.Length > 0 ? " " + err : "");
            return code == "200";
        }
        finally
        {
            try { File.Delete(file); } catch { }
        }
    }

    private static bool IsFirewallStage(DropTool.Stage stage) =>
        stage == DropTool.Stage.Firewall || stage == DropTool.Stage.Prepare;

    private static int ThemeCount(ResourceMetrics.Sample sample) =>
        sample.Subscriptions.TryGetValue("ThemeListeners", out var n) ? n : 0;

    private static void Check(bool ok, string what, ref bool pass)
    {
        Console.WriteLine((ok ? "  PASS " : "  FAIL ") + what);
        if (!ok) pass = false;
    }

    private static bool WaitUntil(Func<bool> condition, int timeoutMs)
    {
        DateTime until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < until)
        {
            if (condition()) return true;
            Pump(40);
        }
        return condition();
    }

    /// <summary>Runs the UI dispatcher for about <paramref name="ms"/> so the window keeps animating and responding.</summary>
    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(Math.Max(1, ms)) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
