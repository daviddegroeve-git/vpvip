using System.IO;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class LocalSubtitleFinderTests : IDisposable
{
    private readonly string _tempDir;

    public LocalSubtitleFinderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"vpvip_sub_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void FindBestSubtitle_PrefersExactStemMatch()
    {
        var video = Path.Combine(_tempDir, "Movie.2024.mkv");
        var exact = Path.Combine(_tempDir, "Movie.2024.srt");
        var other = Path.Combine(_tempDir, "Other.srt");
        File.WriteAllText(video, "");
        File.WriteAllText(exact, "");
        File.WriteAllText(other, "");

        var finder = new LocalSubtitleFinder();
        Assert.Equal(exact, finder.FindBestSubtitle(video, "en"));
    }

    [Fact]
    public void FindBestSubtitle_PrefersLanguageTaggedStemMatch()
    {
        var video = Path.Combine(_tempDir, "Movie.2024.mkv");
        var esSub = Path.Combine(_tempDir, "Movie.2024.es.srt");
        var enSub = Path.Combine(_tempDir, "Movie.2024.en.srt");
        File.WriteAllText(video, "");
        File.WriteAllText(esSub, "");
        File.WriteAllText(enSub, "");

        var finder = new LocalSubtitleFinder();
        Assert.Equal(enSub, finder.FindBestSubtitle(video, "en"));
        Assert.Equal(esSub, finder.FindBestSubtitle(video, "es"));
    }

    [Fact]
    public void FindBestSubtitle_FallsBackToSingleSubtitleInFolder()
    {
        var video = Path.Combine(_tempDir, "VideoFile.mkv");
        var onlySub = Path.Combine(_tempDir, "English_Subtitles.ass");
        File.WriteAllText(video, "");
        File.WriteAllText(onlySub, "");

        var finder = new LocalSubtitleFinder();
        Assert.Equal(onlySub, finder.FindBestSubtitle(video, "en"));
    }

    [Fact]
    public void FindBestSubtitle_ReturnsNull_WhenNoneExist()
    {
        var video = Path.Combine(_tempDir, "VideoFile.mkv");
        File.WriteAllText(video, "");

        var finder = new LocalSubtitleFinder();
        Assert.Null(finder.FindBestSubtitle(video, "en"));
    }
}
