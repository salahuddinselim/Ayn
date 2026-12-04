using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using QRCoder;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Tools.Drop;

namespace WindowsBuddy.Tools.Personal;

public sealed class QrWifiTool : AynPersonalToolBase, IDisposable
{
    private System.Windows.Controls.TextBox _input;
    private Image _image;
    private TextBlock _status;
    private ComboBox _profiles;
    private byte[] _qrPng;
    private TcpListener _server;
    private bool _sharing;
    private string _shareToken = "";
    private string _expectedHost = "";
    // 0 until one client claims the one-time QR image. Set with Interlocked so two requests cannot both get it.
    private int _pngClaimed;
    private DateTime _shareDeadline;
    private readonly SemaphoreSlim _clientSlots = new(8);
    private readonly object _pngLock = new();
    private readonly DispatcherTimer _shareTimer;

    /// <summary>True for exactly one caller until the flag is reset to 0. Used so a one-time link is handed out once.</summary>
    public static bool TryClaimOnce(ref int flag) => Interlocked.CompareExchange(ref flag, 1, 0) == 0;

    /// <summary>Shown wherever the LAN share is offered. The link is not encrypted, so it is only for networks the user trusts.</summary>
    public const string HttpNotice =
        "Share on LAN uses unencrypted HTTP. Anyone on this network who can see the traffic could read the Wi-Fi password. Share only on a network you trust.";

    public override string Id => "qr";
    public override string DisplayName => "QR & Wi-Fi Share";
    public override bool RequiresNetwork => true;

    public override double DesiredWidth => 620.0;
    public override double DesiredHeight => 380.0;

    public QrWifiTool()
    {
        OrderIndex = 10;
        _shareTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _shareTimer.Tick += (_, _) =>
        {
            if (_sharing && DateTime.Now >= _shareDeadline) StopShare("Share link expired.");
        };
    }

    // QR & Wi-Fi share — show a QR code, not a generic grid menu.
    public override UIElement CreateIcon(double size, Brush stroke) => FluentIcons.Create("qr_code", size, stroke, filled: false);


    protected override FrameworkElement BuildView()
    {
        // The capsule header already shows the tool title; no second heading here.
        // Two columns, top-aligned: controls on the left, the QR preview card on the right.
        var root = new Grid { Margin = new Thickness(18, 14, 18, 12), VerticalAlignment = VerticalAlignment.Top };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16.0) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        left.Children.Add(FieldLabel("Custom QR text"));
        _input = new System.Windows.Controls.TextBox
        {
            Height = 32,
            Padding = new Thickness(10, 6, 10, 6),
            Background = ThemeTokens.Surface2,
            Foreground = ThemeTokens.Text,
            CaretBrush = ThemeTokens.Text,
            BorderBrush = ThemeTokens.Border,
            BorderThickness = new Thickness(1),
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = "A link, a code or any text"
        };
        left.Children.Add(_input);

        var customRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        customRow.Children.Add(BreaksTool.ActionButton("Generate QR", Generate));
        customRow.Children.Add(BreaksTool.ActionButton("Save PNG", SavePng));
        left.Children.Add(customRow);

        left.Children.Add(new Border { Height = 1, Background = ThemeTokens.Border, Margin = new Thickness(0, 14, 0, 14) });
        left.Children.Add(FieldLabel("Wi-Fi password saved on this PC"));
        // BuddyComboBox carries the themed item template (no Aero light-grey popup with white text).
        _profiles = WindowsBuddy.BuddyCapsule.UI.BuddyComboBox.Create(13.0, 260);
        _profiles.Height = 32;
        _profiles.HorizontalAlignment = HorizontalAlignment.Left;
        left.Children.Add(_profiles);
        var wifiRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        wifiRow.Children.Add(BreaksTool.ActionButton("Make Wi-Fi QR", UseProfile));
        wifiRow.Children.Add(BreaksTool.ActionButton("Share on LAN", ToggleShare));
        left.Children.Add(wifiRow);

        // The share link is plain HTTP. The QR image carries the Wi-Fi password, so this must be visible before the user shares.
        left.Children.Add(new TextBlock
        {
            Text = HttpNotice,
            Foreground = ThemeTokens.Warning,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 0),
        });
        _status = new TextBlock { Foreground = ThemeTokens.Text2, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        left.Children.Add(_status);
        Grid.SetColumn(left, 0);
        root.Children.Add(left);

        var preview = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        preview.Children.Add(FieldLabel("Preview"));
        _image = new Image { Width = 150, Height = 150, Stretch = Stretch.Uniform };
        preview.Children.Add(new Border
        {
            Background = System.Windows.Media.Brushes.White,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8),
            Child = _image
        });
        var card = new Border
        {
            Background = ThemeTokens.Surface2,
            BorderBrush = ThemeTokens.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(20, 16, 20, 16),
            VerticalAlignment = VerticalAlignment.Top,
            Child = preview
        };
        Grid.SetColumn(card, 2);
        root.Children.Add(card);

        LoadProfiles();
        // Show a real QR code straight away, so the preview box is never empty.
        if (string.IsNullOrWhiteSpace(_input.Text))
        {
            _input.Text = "https://salah-uddin-selim.vercel.app/";
        }
        Generate();
        return root;
    }

    private static TextBlock FieldLabel(string text)
    {
        return new TextBlock
        {
            Text = text,
            Foreground = ThemeTokens.Text2,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 6)
        };
    }

    private void Generate()
    {
        var text = _input.Text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            _status.Text = "Type something or choose a Wi-Fi profile first.";
            return;
        }
        try
        {
            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
            var png = new PngByteQRCode(data).GetGraphic(8);
            lock (_pngLock) _qrPng = png;
            var bitmap = new BitmapImage();
            using (var ms = new MemoryStream(png))
            {
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = ms;
                bitmap.EndInit();
            }
            bitmap.Freeze();
            _image.Source = bitmap;
            _status.Text = $"QR ready for {text.Length} characters.";
        }
        catch (Exception ex) { _status.Text = "QR failed: " + ex.Message; }
    }

    private void SavePng()
    {
        byte[] png;
        lock (_pngLock) png = _qrPng;
        if (png == null) { _status.Text = "Generate a QR first."; return; }
        try
        {
            // The image holds the Wi-Fi password, so it is never placed on the Desktop by default.
            // The user picks where it goes, and is reminded to delete it.
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Save Wi-Fi QR",
                FileName = "wifi-qr.png",
                DefaultExt = ".png",
                Filter = "PNG image|*.png",
            };
            if (dialog.ShowDialog() != true) { _status.Text = "Save cancelled."; return; }
            File.WriteAllBytes(dialog.FileName, png);
            _status.Text = "Saved. Delete this file when you are done: a Wi-Fi QR contains the password.";
        }
        catch (Exception ex) { _status.Text = "Save failed: " + ex.Message; }
    }

    private void LoadProfiles()
    {
        _profiles.Items.Clear();
        try
        {
            foreach (var line in RunNetsh(new[] { "wlan", "show", "profiles" }).Split('\n'))
            {
                var idx = line.IndexOf(':');
                if (idx < 0) continue;
                var name = line.Substring(idx + 1).Trim();
                if (IsSafeProfileName(name)) _profiles.Items.Add(name);
            }
            if (_profiles.Items.Count > 0) _profiles.SelectedIndex = 0;
        }
        catch { }
    }

    private static bool IsSafeProfileName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 32 && Regex.IsMatch(name, @"^[A-Za-z0-9 _-]+$");

    private static string EscapeWifi(string value) =>
        value.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace(":", "\\:").Replace("\"", "\\\"");

    private void UseProfile()
    {
        var name = _profiles.SelectedItem as string;
        if (!IsSafeProfileName(name)) { _status.Text = "Choose a valid saved Wi-Fi profile."; return; }
        try
        {
            var detail = RunNetsh(new[] { "wlan", "show", "profile", $"name={name}", "key=clear" });
            var password = "";
            foreach (var line in detail.Split('\n'))
            {
                if (line.IndexOf("Key Content", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var idx = line.IndexOf(':');
                    if (idx >= 0) password = line.Substring(idx + 1).Trim();
                }
            }
            if (string.IsNullOrEmpty(password))
            {
                _status.Text = "No saved password found for this network.";
                return;
            }
            _input.Text = $"WIFI:T:WPA;S:{EscapeWifi(name)};P:{EscapeWifi(password)};;";
            Generate();
            _status.Text = $"Wi-Fi QR for '{name}' is ready. Keep it private.";
        }
        catch (Exception ex) { _status.Text = "Could not read profile: " + ex.Message; }
    }

    private static string RunNetsh(string[] args)
    {
        var psi = new ProcessStartInfo("netsh")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        using var p = Process.Start(psi);
        return p?.StandardOutput.ReadToEnd() ?? "";
    }

    private void ToggleShare()
    {
        if (_sharing) { StopShare("LAN sharing stopped."); return; }
        byte[] png;
        lock (_pngLock) png = _qrPng;
        if (png == null) { _status.Text = "Generate a QR first, then share."; return; }
        try
        {
            _shareToken = Guid.NewGuid().ToString("N");
            Interlocked.Exchange(ref _pngClaimed, 0);
            _shareDeadline = DateTime.Now.AddMinutes(5);
            // Bind only to the selected private LAN adapter, never to 0.0.0.0.
            var lanAddress = LocalAddress();
            if (lanAddress == null) { _status.Text = "No private LAN address is available."; return; }
            _expectedHost = lanAddress.ToString() + ":8787";
            _server = new TcpListener(lanAddress, 8787);
            _server.Start();
            _sharing = true;
            _shareTimer.Start();
            _ = Task.Run(ServeLoop);
            _status.Text = $"Share this for 5 minutes: http://{LocalIp()}:8787/{_shareToken}  (one-time link, keep it private). " + HttpNotice;
        }
        catch (Exception ex) { _status.Text = "Share failed: " + ex.Message; }
    }

    private void StopShare(string message)
    {
        _sharing = false;
        _shareTimer.Stop();
        _server?.Stop();
        _server = null;
        _shareToken = "";
        _status.Text = message;
    }

    private async Task ServeLoop()
    {
        while (_sharing && _server != null)
        {
            try
            {
                var client = await _server.AcceptTcpClientAsync();
                if (!await _clientSlots.WaitAsync(0)) { client.Dispose(); continue; }
                _ = Task.Run(() => { try { HandleClient(client); } finally { _clientSlots.Release(); } });
            }
            catch { break; }
        }
    }

    private void HandleClient(TcpClient client)
    {
        try
        {
            using (client)
            {
                client.ReceiveTimeout = 3000;
                client.SendTimeout = 3000;
                var stream = client.GetStream();
                var buffer = new byte[1024];
                var read = stream.Read(buffer, 0, buffer.Length);
                if (read <= 0) return;
                var request = Encoding.ASCII.GetString(buffer, 0, read);
                var parts = request.Split(' ');
                if (parts.Length < 2 || !parts[0].Equals("GET", StringComparison.OrdinalIgnoreCase)) return;
                var path = parts[1];
                var token = _shareToken;
                if (string.IsNullOrEmpty(token)) return;
                // Exact paths only; StartsWith would accept unrelated resources.
                if (!path.Equals("/" + token, StringComparison.Ordinal) &&
                    !path.Equals("/" + token + "/qr.png", StringComparison.OrdinalIgnoreCase)) return;
                // Reject DNS rebinding / proxy confusion via Host header validation.
                if (string.IsNullOrEmpty(_expectedHost) ||
                    request.IndexOf("Host: " + _expectedHost, StringComparison.OrdinalIgnoreCase) < 0) return;

                byte[] png;
                lock (_pngLock) png = _qrPng;
                var isPng = path.EndsWith("/qr.png", StringComparison.OrdinalIgnoreCase);
                // The QR image is the one-time item. Claim it before writing, so a second request cannot also receive it.
                if (isPng && !TryClaimOnce(ref _pngClaimed)) return;
                var body = isPng ? (png ?? []) : Encoding.UTF8.GetBytes(
                    "<!doctype html><html><head><meta charset='utf-8'><title>Ayn Wi-Fi</title></head>" +
                    "<body style='background:#0b0b0c;color:#fff;font-family:Arial;padding:40px'>" +
                    "<h2>Ayn Wi-Fi share</h2><p>Scan to join the network. This link expires in 5 minutes.</p>" +
                    $"<img src='/{token}/qr.png' width='280' height='280'/></body></html>");
                var type = isPng ? "image/png" : "text/html; charset=utf-8";
                var header = $"HTTP/1.1 200 OK\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
                var bytes = Encoding.ASCII.GetBytes(header);
                stream.Write(bytes, 0, bytes.Length);
                stream.Write(body, 0, body.Length);
                // The QR image carries the Wi-Fi password, so the link works once: after the image is sent,
                // the token is cleared and sharing stops. The page alone never reveals the password.
                if (isPng)
                {
                    _shareToken = "";
                    System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() => StopShare("Link used once. Sharing stopped.")));
                }
            }
        }
        catch { }
    }

    private static IPAddress? LocalAddress()
    {
        try
        {
            return Dns.GetHostAddresses(Dns.GetHostName())
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork &&
                                     !IPAddress.IsLoopback(a) &&
                                     DropNetwork.IsPrivate(a));
        }
        catch { return null; }
    }

    private static string LocalIp() => LocalAddress()?.ToString() ?? "<this-pc>";

    public void Dispose()
    {
        _sharing = false;
        _shareTimer?.Stop();
        _server?.Stop();
        _clientSlots.Dispose();
    }
}
