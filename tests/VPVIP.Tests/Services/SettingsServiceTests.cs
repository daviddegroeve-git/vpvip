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
        Assert.False(settings.SubtitlesBackground);
        Assert.False(settings.ShowRemainingTime);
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
                SubtitlesBackground = true,
                ShowRemainingTime = true,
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
            Assert.True(loaded.SubtitlesBackground);
            Assert.True(loaded.ShowRemainingTime);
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

    [Fact]
    public async Task LoadAsync_CoalescesNullRecentFiles_ToEmptyList()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vpvip_nulls_{Guid.NewGuid()}.json");
        try
        {
            await File.WriteAllTextAsync(path, """{"PreferredSubtitleLanguage": null, "RecentFiles": null}""");
            var svc = new SettingsService(path);

            var settings = await svc.LoadAsync();

            Assert.NotNull(settings.RecentFiles);
            Assert.Empty(settings.RecentFiles);
            Assert.Equal("en", settings.PreferredSubtitleLanguage);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task SaveAsync_ConcurrentCalls_DoNotCorruptOrThrow()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vpvip_concurrent_{Guid.NewGuid()}.json");
        try
        {
            var svc = new SettingsService(path);
            var tasks = Enumerable.Range(0, 20).Select(i => svc.SaveAsync(new AppSettings { Volume = i }));
            await Task.WhenAll(tasks);

            var loaded = await svc.LoadAsync();
            Assert.InRange(loaded.Volume, 0, 19);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task LoadAsync_NormalizesSubtitleProvider_AndRoundTripsPodnapisi()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vpvip_provider_{Guid.NewGuid()}.json");
        try
        {
            await File.WriteAllTextAsync(path, """{"SubtitleProvider": "INVALID"}""");
            var svc = new SettingsService(path);

            var invalidLoaded = await svc.LoadAsync();
            Assert.Equal("auto", invalidLoaded.SubtitleProvider);

            invalidLoaded.SubtitleProvider = "Podnapisi";
            await svc.SaveAsync(invalidLoaded);
            var roundTripped = await svc.LoadAsync();
            Assert.Equal("keyless", roundTripped.SubtitleProvider);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
