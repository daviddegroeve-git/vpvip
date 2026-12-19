using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class PlaybackPositionServiceTests
{
    [Fact]
    public void RecordPosition_And_ShouldPromptResume_ReturnsSavedPosition_WhenMidVideo()
    {
        var settings = new AppSettings();
        var file = @"C:\Videos\movie.mkv";

        PlaybackPositionService.RecordPosition(settings, file, 120_000, 600_000);

        Assert.True(PlaybackPositionService.ShouldPromptResume(settings, file, out var pos));
        Assert.Equal(120_000, pos);
    }

    [Fact]
    public void RecordPosition_ClearsPosition_WhenNearStartOrEnd()
    {
        var settings = new AppSettings();
        var file = @"C:\Videos\movie.mkv";

        PlaybackPositionService.RecordPosition(settings, file, 120_000, 600_000);
        PlaybackPositionService.RecordPosition(settings, file, 598_000, 600_000); // within 2s of end

        Assert.False(PlaybackPositionService.ShouldPromptResume(settings, file, out _));
    }

    [Fact]
    public void MarkNeverForFile_PreventsFuturePrompts_ForThatFileOnly()
    {
        var settings = new AppSettings();
        var file1 = @"C:\Videos\movie1.mkv";
        var file2 = @"C:\Videos\movie2.mkv";

        PlaybackPositionService.RecordPosition(settings, file1, 90_000, 600_000);
        PlaybackPositionService.RecordPosition(settings, file2, 90_000, 600_000);

        PlaybackPositionService.MarkNeverForFile(settings, file1);

        Assert.False(PlaybackPositionService.ShouldPromptResume(settings, file1, out _));
        Assert.True(PlaybackPositionService.ShouldPromptResume(settings, file2, out _));
    }

    [Fact]
    public void DisableResumePrompts_PreventsPrompts_ForAllFiles()
    {
        var settings = new AppSettings();
        var file = @"C:\Videos\movie.mkv";
        PlaybackPositionService.RecordPosition(settings, file, 90_000, 600_000);

        PlaybackPositionService.DisableResumePrompts(settings);

        Assert.False(settings.RememberLastPosition);
        Assert.False(PlaybackPositionService.ShouldPromptResume(settings, file, out _));
    }

    [Fact]
    public void ShouldPromptFolderResume_ReturnsLastPlayedFileAndPosition_InFolder()
    {
        var settings = new AppSettings();
        var folder = @"C:\Shows\Ballers";
        var ep1 = @"C:\Shows\Ballers\ep01.mkv";
        var ep3 = @"C:\Shows\Ballers\ep03.mkv";

        PlaybackPositionService.RecordFolderFile(settings, folder, ep3);
        PlaybackPositionService.RecordPosition(settings, ep3, 300_000, 1_800_000);

        Assert.True(PlaybackPositionService.ShouldPromptFolderResume(settings, folder, [ep1, ep3], out var resumeFile, out var posMs));
        Assert.Equal(ep3, resumeFile);
        Assert.Equal(300_000, posMs);
    }

    [Fact]
    public void MarkNeverForFolder_PreventsFutureFolderPrompts()
    {
        var settings = new AppSettings();
        var folder = @"C:\Shows\Ballers";
        var ep3 = @"C:\Shows\Ballers\ep03.mkv";

        PlaybackPositionService.RecordFolderFile(settings, folder, ep3);
        PlaybackPositionService.RecordPosition(settings, ep3, 300_000, 1_800_000);
        PlaybackPositionService.MarkNeverForFolder(settings, folder);

        Assert.False(PlaybackPositionService.ShouldPromptFolderResume(settings, folder, [ep3], out _, out _));
    }
}
