using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using WindowsBuddy.Core;
using WindowsBuddy.Services;

namespace WindowsBuddy.Tools.Files;

public sealed class ConvertSettings
{
	private static readonly string StatePath = Path.Combine(AppPaths.RoamingAppData, AppPaths.FolderName, "converter_state.json");

	public OutFormat Format { get; set; }

	public SizeMode Mode { get; set; }

	public int Quality { get; set; }

	public double TargetValue { get; set; }

	public bool TargetInMB { get; set; }

	public int ResizeLongEdge { get; set; }

	public int CustomLongEdge { get; set; }

	public SaveTarget SaveTo { get; set; }

	public string CustomFolder { get; set; }

	/// <summary>Folders the user added for converted files. Shared by Photos and Documents.</summary>
	public List<string> SavedFolders { get; set; } = new List<string>();

	/// <summary>Adds a folder to the saved list (once) and selects it as the save target.</summary>
	public void UseFolder(string path)
	{
		if (string.IsNullOrWhiteSpace(path)) return;
		var full = System.IO.Path.GetFullPath(path).TrimEnd('\\');
		if (!SavedFolders.Any(f => string.Equals(f, full, StringComparison.OrdinalIgnoreCase)))
		{
			SavedFolders.Add(full);
		}
		CustomFolder = full;
		SaveTo = SaveTarget.Custom;
	}

	/// <summary>Removes a folder from the saved list. If it was the selected target, the target goes back to next to each original.</summary>
	public void ForgetFolder(string path)
	{
		SavedFolders.RemoveAll(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase));
		if (string.Equals(CustomFolder, path, StringComparison.OrdinalIgnoreCase))
		{
			CustomFolder = null;
			SaveTo = SaveTarget.SameFolder;
		}
	}

	/// <summary>
	/// The folder a converted file goes to, for the given original. Never the same file: callers add "(1)" when the name is taken.
	/// </summary>
	public string FolderFor(string originalPath)
	{
		switch (SaveTo)
		{
			case SaveTarget.Downloads:
				return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) is { } profile
					? Path.Combine(profile, "Downloads")
					: Path.GetDirectoryName(originalPath);
			case SaveTarget.Custom:
				return CustomFolder;
			default:
				return Path.GetDirectoryName(originalPath);
		}
	}

	/// <summary>Human-readable destination with the full path, for status lines.</summary>
	[ScriptIgnore]
	public string DestinationText
	{
		get
		{
			switch (SaveTo)
			{
				case SaveTarget.Downloads:
					return "Saved in " + FolderFor("x");
				case SaveTarget.Custom:
					return string.IsNullOrEmpty(CustomFolder) ? "Saved next to each original" : "Saved in " + CustomFolder;
				default:
					return "Saved next to each original";
			}
		}
	}

	[ScriptIgnore]
	public bool IsLossless
	{
		get
		{
			return Format is OutFormat.Png or OutFormat.Ico or OutFormat.Bmp or OutFormat.Gif or OutFormat.Tiff;
		}
	}

	[ScriptIgnore]
	public bool UsesTarget
	{
		get
		{
			if (Mode == SizeMode.Target)
			{
				return !IsLossless;
			}
			return false;
		}
	}

	[ScriptIgnore]
	public long TargetBytes
	{
		get
		{
			double num = Math.Max(0.001, TargetValue);
			return (long)Math.Round(num * (TargetInMB ? 1048576.0 : 1024.0));
		}
	}

	public ConvertSettings()
	{
		Format = OutFormat.Jpg;
		Mode = SizeMode.Quality;
		Quality = 80;
		TargetValue = 500.0;
		TargetInMB = false;
		ResizeLongEdge = 0;
		CustomLongEdge = 1600;
		SaveTo = SaveTarget.SameFolder;
		CustomFolder = null;
	}

	public ConvertSettings Clone()
	{
		return (ConvertSettings)MemberwiseClone();
	}

	public static ConvertSettings Load()
	{
		try
		{
			if (File.Exists(StatePath))
			{
				ConvertSettings convertSettings = new JavaScriptSerializer().Deserialize<ConvertSettings>(PersistenceHelper.ReadShared(StatePath));
				if (convertSettings != null)
				{
					convertSettings.Quality = Math.Max(1, Math.Min(100, convertSettings.Quality));
					if (convertSettings.TargetValue <= 0.0)
					{
						convertSettings.TargetValue = 500.0;
					}
					if (convertSettings.ResizeLongEdge < 0)
					{
						convertSettings.ResizeLongEdge = 0;
					}
					if (convertSettings.CustomLongEdge < 16)
					{
						convertSettings.CustomLongEdge = 1600;
					}
					convertSettings.SavedFolders ??= new List<string>();
					// An older version kept one custom folder: move it into the list.
					if (!string.IsNullOrEmpty(convertSettings.CustomFolder) && !convertSettings.SavedFolders.Contains(convertSettings.CustomFolder, StringComparer.OrdinalIgnoreCase))
					{
						convertSettings.SavedFolders.Add(convertSettings.CustomFolder);
					}
					// Folders that were deleted from disk are dropped quietly.
					convertSettings.SavedFolders.RemoveAll(f => !Directory.Exists(f));
					if (convertSettings.SaveTo == SaveTarget.Custom && (string.IsNullOrEmpty(convertSettings.CustomFolder) || !Directory.Exists(convertSettings.CustomFolder)))
					{
						convertSettings.SaveTo = SaveTarget.SameFolder;
					}
					return convertSettings;
				}
			}
		}
		catch (Exception ex)
		{
			TransactionLogger.Warn("Converter: state load failed: " + ex.Message);
		}
		return new ConvertSettings();
	}

	public void Save()
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(StatePath));
			PersistenceHelper.SafeWriteAllText(StatePath, new JavaScriptSerializer().Serialize(this));
		}
		catch (Exception error)
		{
			PersistenceHelper.ReportSaveFailure(StatePath, error);
		}
	}
}
