using System.IO;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class SettingsServiceTests
{
    [Fact]
    public async Task LoadAsync_ReturnsDefaults_WhenFileDoesNotExist()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vpvip_test_{Guid.NewGuid()}.json");
        var svc = new SettingsService(path);

        var settings = await svc.LoadAsync();

        Assert.Equal("en", settings.PreferredSubtitleLanguage);
        Assert.True(settings.AutoFetchSubtitles);
        Assert.Equal(10, settings.SeekStepSeconds);
        Assert.Equal(80, settings.Volume);
        Assert.False(settings.IsMuted);
        Assert.Empty(settings.RecentFiles);
    }

    [Fact]
    public async Task SaveAsync_And_LoadAsync_RoundTripsSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vpvip_roundtrip_{Guid.NewGuid()}.json");
        try
        {
            var svc = new SettingsService(path);
            var original = new AppSettings
            {
                PreferredSubtitleLanguage = "es",
                OpenSubtitlesApiKey = "test-key-123",
                AutoFetchSubtitles = false,
                SeekStepSeconds = 15,
                Volume = 65,
                IsMuted = true,
                RecentFiles = [@"C:\Videos\movie.mkv"]
            };

            await svc.SaveAsync(original);
            var loaded = await svc.LoadAsync();

            Assert.Equal("es", loaded.PreferredSubtitleLanguage);
            Assert.Equal("test-key-123", loaded.OpenSubtitlesApiKey);
            Assert.False(loaded.AutoFetchSubtitles);
            Assert.Equal(15, loaded.SeekStepSeconds);
            Assert.Equal(65, loaded.Volume);
            Assert.True(loaded.IsMuted);
            Assert.Single(loaded.RecentFiles);
            Assert.Equal(@"C:\Videos\movie.mkv", loaded.RecentFiles[0]);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task LoadAsync_ReturnsDefaults_WhenJsonIsCorrupt()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vpvip_corrupt_{Guid.NewGuid()}.json");
        try
        {
            await File.WriteAllTextAsync(path, "{ not valid json !!!");
            var svc = new SettingsService(path);

            var settings = await svc.LoadAsync();

            Assert.Equal("en", settings.PreferredSubtitleLanguage);
            Assert.Equal(10, settings.SeekStepSeconds);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
