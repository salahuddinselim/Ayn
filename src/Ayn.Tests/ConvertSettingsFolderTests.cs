using System;
using System.IO;
using WindowsBuddy.Tools.Files;
using Xunit;

namespace Ayn.Tests;

/// <summary>The saved-folder list that Photos and Documents share: adding, choosing, forgetting, and the path shown.</summary>
public class ConvertSettingsFolderTests
{
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "Ayn Convert Test");

    [Fact]
    public void UseFolder_AddsEachFolderOnce_AndSelectsIt()
    {
        var s = new ConvertSettings();

        s.UseFolder(Folder);
        s.UseFolder(Folder + "\\");

        Assert.Single(s.SavedFolders);
        Assert.Equal(SaveTarget.Custom, s.SaveTo);
        Assert.Equal(Path.GetFullPath(Folder).TrimEnd('\\'), s.CustomFolder);
    }

    [Fact]
    public void ForgetFolder_OfTheSelectedFolder_GoesBackToNextToTheOriginal()
    {
        var s = new ConvertSettings();
        s.UseFolder(Folder);

        s.ForgetFolder(s.CustomFolder);

        Assert.Empty(s.SavedFolders);
        Assert.Equal(SaveTarget.SameFolder, s.SaveTo);
    }

    [Fact]
    public void FolderFor_SameFolder_IsTheOriginalsFolder()
    {
        var s = new ConvertSettings { SaveTo = SaveTarget.SameFolder };

        Assert.Equal(Path.GetDirectoryName(@"C:\Photos\cat.jpg"), s.FolderFor(@"C:\Photos\cat.jpg"));
    }

    [Fact]
    public void FolderFor_Custom_IsTheChosenFolder_AndTheTextShowsTheFullPath()
    {
        var s = new ConvertSettings();
        s.UseFolder(Folder);

        Assert.Equal(s.CustomFolder, s.FolderFor(@"C:\Photos\cat.jpg"));
        Assert.Contains(s.CustomFolder, s.DestinationText);
        Assert.StartsWith("Saved in ", s.DestinationText);
    }
}
