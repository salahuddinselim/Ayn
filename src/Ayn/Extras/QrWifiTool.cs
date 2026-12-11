using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using QRCoder;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.Tools.Personal;

/// <summary>
/// Makes QR codes, including a Wi-Fi join code from a network saved on this PC. The Wi-Fi QR is only shown on
/// this screen (or saved where the user chooses): it carries the password, so it is never served over the network.
/// </summary>
public sealed class QrWifiTool : AynPersonalToolBase
{
    private System.Windows.Controls.TextBox _input;
    private Image _image;
    private TextBlock _status;
    private ComboBox _profiles;
    private byte[] _qrPng;
    private readonly object _pngLock = new();

    /// <summary>Shown under the Wi-Fi controls: how to share the code without sending the password anywhere.</summary>
    public const string ScanNotice =
        "Point the other phone's camera at this QR to join. The password stays on this screen and is never sent over the network.";

    /// <summary>The first entry in the network list. No saved network is shown until the user opens the list.</summary>
    public const string ChooseNetwork = "Choose a network";

    public override string Id => "qr";
    public override string DisplayName => "QR & Wi-Fi Share";

    public override double DesiredWidth => 620.0;
    public override double DesiredHeight => 380.0;

    public QrWifiTool()
    {
        OrderIndex = 10;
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
        left.Children.Add(wifiRow);

        left.Children.Add(new TextBlock
        {
            Text = ScanNotice,
            Foreground = ThemeTokens.Text2,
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
        var names = new List<string>();
        try
        {
            foreach (var line in RunNetsh(new[] { "wlan", "show", "profiles" }).Split('\n'))
            {
                var idx = line.IndexOf(':');
                if (idx < 0) continue;
                var name = line.Substring(idx + 1).Trim();
                if (IsSafeProfileName(name)) names.Add(name);
            }
        }
        catch { }
        ShowProfiles(names);
    }

    /// <summary>
    /// Lists the networks with none picked, so opening this page (or sharing the screen) never shows a network name.
    /// </summary>
    private void ShowProfiles(IEnumerable<string> names)
    {
        _profiles.Items.Clear();
        _profiles.Items.Add(ChooseNetwork);
        foreach (var name in names) _profiles.Items.Add(name);
        _profiles.SelectedIndex = 0;
    }

    private static bool IsSafeProfileName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 32 && Regex.IsMatch(name, @"^[A-Za-z0-9 _-]+$");

    private static string EscapeWifi(string value) =>
        value.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace(":", "\\:").Replace("\"", "\\\"");

    private void UseProfile()
    {
        var name = _profiles.SelectedItem as string;
        if (_profiles.SelectedIndex <= 0 || !IsSafeProfileName(name)) { _status.Text = "Choose a saved Wi-Fi network first."; return; }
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
}
