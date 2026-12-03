using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsBuddy.BuddyCapsule.Renderer;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Extras;
using Microsoft.Win32;

namespace WindowsBuddy.Tools.Personal;

public sealed class DocConvertTool : AynPersonalToolBase
{
    private System.Windows.Controls.ComboBox _format;
    private TextBlock _status;
    private string _source = "";

    private static readonly string[] Formats = ["pdf", "docx", "xlsx", "pptx", "rtf", "txt", "html", "odt", "csv"];

    public DocConvertTool() => OrderIndex = 11;

    public override string Id => "docs";
    public override string DisplayName => "Doc Converter";

    public override double DesiredWidth => 560.0;
    public override double DesiredHeight => 300.0;

    public override UIElement CreateIcon(double size, Brush stroke) => VectorIcons.CreateFilesIcon(size, stroke);

    private static readonly string[] InputExtensions = [".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".rtf", ".odt", ".txt", ".csv", ".html", ".htm"];

    private TextBlock _dropText;
    private Border _dropZone;

    protected override FrameworkElement BuildView()
    {
        var root = new StackPanel { Margin = new Thickness(18, 12, 18, 12) };


        _status = new TextBlock
        {
            Foreground = ThemeTokens.Text2,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0)
        };

        // Drop zone: dashed, rounded corners. Accepts dragged files, or a click opens the file picker.
        _dropText = new TextBlock
        {
            Text = "Drop a document here, or click to choose one",
            Foreground = ThemeTokens.Text2,
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };
        _dropZone = new Border
        {
            Height = 92,
            Margin = new Thickness(0, 10, 0, 0),
            CornerRadius = new CornerRadius(12),
            BorderBrush = ThemeTokens.Border,
            BorderThickness = new Thickness(1.5),
            Background = ThemeTokens.Surface2,
            Cursor = System.Windows.Input.Cursors.Hand,
            AllowDrop = true,
            Child = _dropText,
        };
        _dropZone.MouseLeftButtonUp += (_, _) => Choose();
        _dropZone.DragEnter += (_, e) => Highlight(e, true);
        _dropZone.DragOver += (_, e) => Highlight(e, true);
        _dropZone.DragLeave += (_, _) => Highlight(null, false);
        _dropZone.Drop += (_, e) => OnDrop(e);
        root.Children.Add(_dropZone);
        root.Children.Add(_status);

        _format = WindowsBuddy.BuddyCapsule.UI.BuddyComboBox.Create(13.0, 140);
        _format.Height = 28;
        foreach (var f in Formats) _format.Items.Add(f.ToUpperInvariant());
        _format.SelectedIndex = 0;

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        row.Children.Add(_format);
        row.Children.Add(BreaksTool.ActionButton("Convert", Convert));
        root.Children.Add(row);

        UpdateStatus();
        return root;
    }

    private void Choose()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a document",
            Filter = "Documents|*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.rtf;*.odt;*.txt;*.csv;*.html;*.htm|All files|*.*"
        };
        if (dialog.ShowDialog() == true)
        {
            _source = dialog.FileName;
            UpdateStatus();
        }
    }

    private void Highlight(DragEventArgs e, bool on)
    {
        if (e != null)
        {
            bool ok = e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            on = ok;
        }
        _dropZone.BorderBrush = on ? ThemeTokens.Accent : ThemeTokens.Border;
    }

    private void OnDrop(DragEventArgs e)
    {
        Highlight(null, false);
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        var doc = files?.FirstOrDefault(p => InputExtensions.Contains(Path.GetExtension(p).ToLowerInvariant()));
        if (doc == null)
        {
            _status.Text = "That file type is not supported. Drop a Word, Excel, PowerPoint, RTF, ODT, TXT, CSV or HTML file.";
            return;
        }
        _source = doc;
        UpdateStatus();
    }
    private static string? FindSoffice()
    {
        var candidates = new[]
        {
            @"C:\Program Files\LibreOffice\program\soffice.exe",
            @"C:\Program Files (x86)\LibreOffice\program\soffice.exe"
        };
        foreach (var c in candidates) if (File.Exists(c)) return c;
        return null;
    }

    private void Convert()
    {
        var soffice = FindSoffice();
        if (soffice == null)
        {
            _status.Text = "LibreOffice is not installed. Install it to convert documents.";
            return;
        }
        if (string.IsNullOrEmpty(_source))
        {
            _status.Text = "Choose a document first.";
            return;
        }
        try
        {
            var target = Formats[_format.SelectedIndex];
            // Same destination choice as the photo converter; with no choice made, the old Desktop folder is used.
            var chosen = WindowsBuddy.Tools.Files.ConvertSettings.Load().FolderFor(_source);
            var outDir = string.IsNullOrEmpty(chosen)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Ayn Converted")
                : chosen;
            Directory.CreateDirectory(outDir);
            var psi = new ProcessStartInfo(soffice)
            {
                ArgumentList =
                {
                    "--headless", "--norestore", "--convert-to", target,
                    "--outdir", outDir, _source
                },
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            if (!SafeProcessRunner.Run(psi, 60000, out _, out _))
            {
                _status.Text = "Conversion failed or timed out. No helper output was trusted.";
                return;
            }
            var expected = Path.Combine(outDir, Path.GetFileNameWithoutExtension(_source) + "." + target);
            _status.Text = File.Exists(expected)
                ? "Saved to " + expected
                : "Conversion finished. Check " + outDir + " for the output.";
        }
        catch (Exception ex) { _status.Text = "Conversion failed: " + ex.Message; }
    }

    private void UpdateStatus()
    {
        var available = FindSoffice() != null;
        _status.Text = (string.IsNullOrEmpty(_source) ? "No document chosen." : "Source: " + Path.GetFileName(_source)) +
                       (available ? "\nLibreOffice found — 9 output formats available." : "\nInstall LibreOffice to enable document conversion.");
    }
}
