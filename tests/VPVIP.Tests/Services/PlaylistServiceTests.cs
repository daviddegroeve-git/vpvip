using System.IO;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class PlaylistServiceTests : IDisposable
{
    private readonly string _tempDir;

    public PlaylistServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"vpvip_pl_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public async Task SaveAsync_And_LoadAsync_RoundTripsVipPlaylist()
    {
        var vipPath = Path.Combine(_tempDir, "favorites.vip");
        var items = new List<PlaylistItem>
        {
            new(@"C:\Videos\Movie1.mkv", "Movie1.mkv"),
            new(@"D:\Shows\Ep02.mp4", "Ep02.mp4")
        };

        await PlaylistService.SaveAsync(vipPath, items);
        var loaded = await PlaylistService.LoadAsync(vipPath);

        Assert.Equal(2, loaded.Count);
        Assert.Equal(@"C:\Videos\Movie1.mkv", loaded[0].FilePath);
        Assert.Equal("Movie1.mkv", loaded[0].Title);
        Assert.Equal(@"D:\Shows\Ep02.mp4", loaded[1].FilePath);
    }

    [Fact]
    public async Task LoadAsync_ReturnsEmptyList_WhenFileMissingOrCorrupt()
    {
        var missing = Path.Combine(_tempDir, "missing.vip");
        Assert.Empty(await PlaylistService.LoadAsync(missing));

        var corrupt = Path.Combine(_tempDir, "corrupt.vip");
        await File.WriteAllTextAsync(corrupt, "{ invalid vip json");
        Assert.Empty(await PlaylistService.LoadAsync(corrupt));
    }

    [Fact]
    public void CollectVideosFromFolder_ReturnsSortedSupportedVideosOnly()
    {
        File.WriteAllText(Path.Combine(_tempDir, "b.mp4"), "");
        File.WriteAllText(Path.Combine(_tempDir, "a.mkv"), "");
        File.WriteAllText(Path.Combine(_tempDir, "notes.txt"), "");
        File.WriteAllText(Path.Combine(_tempDir, "sub.srt"), "");

        var videos = PlaylistService.CollectVideosFromFolder(_tempDir);

        Assert.Equal(2, videos.Count);
        Assert.EndsWith("a.mkv", videos[0]);
        Assert.EndsWith("b.mp4", videos[1]);
    }
}
