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
}
