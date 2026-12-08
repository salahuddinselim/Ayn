using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WindowsBuddy.BuddyCapsule.Theme;

namespace WindowsBuddy.BuddyCapsule.Core;

/// <summary>
/// resting-layout-qa: shows the resting notch with each layout (and each notch style) and reports where the time
/// sits inside the notch, with a picture of each. Corners must put the time at the left edge; Center in the middle.
/// </summary>
internal static class RestingLayoutQa
{
	public static int Run(CapsuleWindow win, string outDir)
	{
		outDir ??= Path.Combine(Path.GetTempPath(), "WindowsBuddyQA", "resting-layout-qa");
		Directory.CreateDirectory(outDir);
		_report = Path.Combine(outDir, "report.txt");
		File.WriteAllText(_report, "");
		var cfg = NotchConfig.Instance;
		int failures = 0;
		string styleBefore = cfg.Style, layoutBefore = cfg.RestingLayout, positionBefore = cfg.Position;
		try
		{
			// A fresh profile greets with "Welcome to Ayn" on the notch first; measure the resting notch after it.
			Pump(12000);
			foreach (string style in new[] { "Compact", "Default", "Wide", "Island", "Dynamic" })
			{
				cfg.Style = style;
				foreach (string layout in new[] { "Corners", "Center" })
				{
					cfg.RestingLayout = layout;
					Pump(900);
					var (row, left, right) = win.RestingRowForQa();
					if (win.Content is FrameworkElement whole && whole.ActualWidth > 0)
					{
						Save(whole, Path.Combine(outDir, $"window_{style}_{layout}.png"));
					}
					if (row == null || !row.IsVisible || row.ActualWidth <= 0)
					{
						Log($"SKIP  {style}/{layout}: resting row not visible");
						continue;
					}
					FrameworkElement card = row;
					while (VisualTreeHelper.GetParent(card) is FrameworkElement up && up.ActualWidth <= row.ActualWidth + 80 && up is not Window) card = up;
					Point l = left.TranslatePoint(new Point(0, 0), card);
					double cardW = card.ActualWidth, leftW = left.ActualWidth;
					double gapLeft = l.X, gapRight = cardW - (l.X + leftW);
					string line = $"{style}/{layout}: notch {cardW:0} px wide, time {leftW:0} px; space left of time {gapLeft:0}, right of time {gapRight:0}";
					bool ok = layout == "Center"
						? Math.Abs(gapLeft - gapRight) <= 3
						: gapLeft < gapRight - 12;
					Log((ok ? "PASS  " : "FAIL  ") + line);
					if (!ok) failures++;
					Save(card, Path.Combine(outDir, $"{style}_{layout}.png"));
				}
			}
			// Position: where the whole notch sits on the screen.
			cfg.Style = "Compact";
			cfg.RestingLayout = "Corners";
			Rect work = SystemParameters.WorkArea;
			foreach (string position in new[] { "Left", "Center", "Right", "Center" })
			{
				cfg.Position = position;
				Pump(1200);
				Rect card = CardOnScreen(win);
				double fromLeft = card.Left - work.Left, fromRight = work.Right - card.Right;
				string line = $"Position {position}: resting notch {card.Width:0} px wide, {fromLeft:0} px from the left edge, {fromRight:0} px from the right edge";
				bool ok = position switch
				{
					"Left" => Math.Abs(fromLeft - NotchPositionRules.EdgeGap) <= 2,
					"Right" => Math.Abs(fromRight - NotchPositionRules.EdgeGap) <= 2,
					_ => Math.Abs(fromLeft - fromRight) <= 2,
				};
				Log((ok ? "PASS  " : "FAIL  ") + line);
				if (!ok) failures++;
				ScreenStrip(win, Path.Combine(outDir, $"screen_{position}.png"));
				win.RequestExpand("QA");
				Pump(1500);
				Rect open = CardOnScreen(win);
				bool inside = open.Left >= work.Left - 1 && open.Right <= work.Right + 1 && open.Width > 600;
				Log((inside ? "PASS  " : "FAIL  ") + $"Position {position}: opened panel {open.Width:0} px wide at {open.Left - work.Left:0}..{open.Right - work.Left:0}, fully on screen");
				if (!inside) failures++;
				win.RequestCollapse("QA");
				Pump(1500);
				Rect back = CardOnScreen(win);
				bool returned = Math.Abs(back.Left - card.Left) <= 2 && Math.Abs(back.Width - card.Width) <= 2;
				Log((returned ? "PASS  " : "FAIL  ") + $"Position {position}: closes back to the same spot ({back.Left - work.Left:0} px from the left)");
				if (!returned) failures++;
			}
			if (Environment.GetEnvironmentVariable("AYN_PROMO_SHOTS") == "1")
			{
				PromoShots(win, outDir);
			}
		}
		catch (Exception ex)
		{
			Log("EXCEPTION " + ex);
			failures++;
		}
		finally
		{
			cfg.Style = styleBefore;
			cfg.RestingLayout = layoutBefore;
			cfg.Position = positionBefore;
		}
		Log(failures == 0 ? "ALL PASSED" : failures + " FAILED");
		// The notch keeps timers and hooks alive, so end the QA process here rather than wait for them.
		Environment.Exit(failures == 0 ? 0 : 1);
		return failures == 0 ? 0 : 1;
	}

	private static string _report;

	/// <summary>The notch card's bounds on screen, in DIPs.</summary>
	private static Rect CardOnScreen(CapsuleWindow win)
	{
		FrameworkElement card = win.NotchCard;
		Point topLeft = card.TranslatePoint(new Point(0, 0), win);
		Point bottomRight = card.TranslatePoint(new Point(card.ActualWidth, card.ActualHeight), win);
		return new Rect(win.Left + topLeft.X, win.Top + topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
	}

	private static void Log(string line)
	{
		Console.WriteLine(line);
		try { File.AppendAllText(_report, line + Environment.NewLine); } catch { }
	}

	private static void Pump(int ms)
	{
		var until = DateTime.UtcNow.AddMilliseconds(ms);
		while (DateTime.UtcNow < until)
		{
			var frame = new DispatcherFrame();
			Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
			Dispatcher.PushFrame(frame);
			System.Threading.Thread.Sleep(15);
		}
	}

	/// <summary>Real screenshots for the promo video: the open notch in each appearance, and the resting notch.</summary>
	private static void PromoShots(CapsuleWindow win, string outDir)
	{
		var cfg = NotchConfig.Instance;
		string themeBefore = cfg.AppTheme;
		cfg.Position = "Center";
		// Never show what is really playing on this PC in a promo shot.
		cfg.ShowNowPlaying = false;
		WindowsBuddy.BuddyCapsule.Behavior.NotchBehaviorConfig.Instance.ShowBrowserMediaInNotch = false;
		WindowsBuddy.BuddyCapsule.Behavior.NotchBehaviorConfig.Instance.ShowMediaWhenPlaybackStarts = false;
		// A plain backdrop under the (topmost) notch, so nothing on the real screen shows through the panel.
		var work = SystemParameters.WorkArea;
		var backdrop = new Window
		{
			WindowStyle = WindowStyle.None,
			ResizeMode = ResizeMode.NoResize,
			ShowInTaskbar = false,
			Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2B, 0x31)),
			Left = work.Left,
			Top = work.Top,
			Width = work.Width,
			Height = work.Height,
			Topmost = true,
		};
		backdrop.Show();
		backdrop.Activate();
		Pump(300);
		win.Topmost = false;
		win.Topmost = true;
		Pump(1500);
		try
		{
			foreach (string theme in ThemeTokens.Ids)
			{
				cfg.AppTheme = theme;
				Pump(900);
				win.RequestExpand("QA");
				Pump(1800);
				Shoot(win, CardOnScreen(win), 0, Path.Combine(outDir, $"promo_open_{theme}.png"));
				win.RequestCollapse("QA");
				Pump(1400);
			}
			cfg.AppTheme = "PureBlack";
			Pump(900);
			Shoot(win, CardOnScreen(win), 0, Path.Combine(outDir, "promo_rest_Center.png"));
			Log("promo shots saved");
		}
		finally
		{
			cfg.AppTheme = themeBefore;
			backdrop.Close();
		}
	}

	private static void Shoot(CapsuleWindow win, Rect r, double pad, string path)
	{
		double dpi = VisualTreeHelper.GetDpi(win).DpiScaleX;
		int x = (int)Math.Max(0, (r.Left - pad) * dpi), y = (int)Math.Max(0, r.Top * dpi);
		int w = (int)((r.Width + 2 * pad) * dpi), h = (int)((r.Height + pad) * dpi);
		using var bmp = new System.Drawing.Bitmap(w, h);
		using (var g = System.Drawing.Graphics.FromImage(bmp))
		{
			g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(w, h));
		}
		bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
	}

	/// <summary>A real screenshot of the top strip of the notch's screen, so the placement can be checked by eye.</summary>
	private static void ScreenStrip(CapsuleWindow win, string path)
	{
		double dpi = VisualTreeHelper.GetDpi(win).DpiScaleX;
		Rect work = SystemParameters.WorkArea;
		int w = (int)(work.Width * dpi), h = (int)(70 * dpi);
		using var bmp = new System.Drawing.Bitmap(w, h);
		using (var g = System.Drawing.Graphics.FromImage(bmp))
		{
			g.CopyFromScreen((int)(work.Left * dpi), (int)(work.Top * dpi), 0, 0, new System.Drawing.Size(w, h));
		}
		bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
	}

	private static void Save(FrameworkElement e, string path)
	{
		const double scale = 3.0;
		var bmp = new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth * scale), (int)Math.Ceiling(e.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
		var dv = new DrawingVisual();
		using (var dc = dv.RenderOpen())
		{
			dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(90, 90, 100)), null, new Rect(0, 0, e.ActualWidth, e.ActualHeight));
			dc.DrawRectangle(new VisualBrush(e), null, new Rect(0, 0, e.ActualWidth, e.ActualHeight));
		}
		bmp.Render(dv);
		var enc = new PngBitmapEncoder();
		enc.Frames.Add(BitmapFrame.Create(bmp));
		using var fs = File.Create(path);
		enc.Save(fs);
	}
}
