using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class SubtitleCoordinatorTests : IDisposable
{
    private readonly string _tempDir;

    public SubtitleCoordinatorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"vpvip_coord_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return handler(request);
        }
    }

    [Fact]
    public async Task ResolveSubtitleAsync_UsesLocalSubtitle_WithoutCallingApi()
    {
        var videoPath = Path.Combine(_tempDir, "Movie.2024.mkv");
        var subPath = Path.Combine(_tempDir, "Movie.2024.srt");
        await File.WriteAllBytesAsync(videoPath, new byte[1024]);
        await File.WriteAllTextAsync(subPath, "1\n00:00:01,000 --> 00:00:02,000\nHello");

        var handler = new StubHandler(_ => throw new InvalidOperationException("API should not be called"));
        using var http = new HttpClient(handler);
        var coordinator = new SubtitleCoordinator(new LocalSubtitleFinder(), new OpenSubtitlesClient(http));
        var settings = new AppSettings { PreferredSubtitleLanguage = "en", OpenSubtitlesApiKey = "key", AutoFetchSubtitles = true };

        var result = await coordinator.ResolveSubtitleAsync(videoPath, settings);

        Assert.Equal(SubtitleResolutionSource.LocalFile, result.Source);
        Assert.Equal(subPath, result.SubtitlePath);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task ResolveSubtitleAsync_FetchesAndCachesSrt_WhenNoLocalSubtitleExists()
    {
        var videoPath = Path.Combine(_tempDir, "The.Matrix.1999.mkv");
        await File.WriteAllBytesAsync(videoPath, new byte[70_000]);

        const string searchJson = """
        {
          "data": [
            {
              "attributes": {
                "language": "en",
                "download_count": 500,
                "moviehash_match": true,
                "files": [{ "file_id": 42, "file_name": "The.Matrix.1999.srt" }]
              }
            }
          ]
        }
        """;
        const string downloadJson = """{ "link": "https://dl.opensubtitles.test/42.srt" }""";
        const string srtContent = "1\n00:00:01,000 --> 00:00:03,000\nWake up, Neo.";

        var handler = new StubHandler(req =>
        {
            var uri = req.RequestUri!.ToString();
            if (uri.Contains("/subtitles?"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(searchJson, Encoding.UTF8, "application/json") });
            if (uri.Contains("/download"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(downloadJson, Encoding.UTF8, "application/json") });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(srtContent, Encoding.UTF8, "text/plain") });
        });

        using var http = new HttpClient(handler);
        var coordinator = new SubtitleCoordinator(new LocalSubtitleFinder(), new OpenSubtitlesClient(http));
        var settings = new AppSettings { PreferredSubtitleLanguage = "en", OpenSubtitlesApiKey = "key", AutoFetchSubtitles = true };

        var result = await coordinator.ResolveSubtitleAsync(videoPath, settings);

        Assert.Equal(SubtitleResolutionSource.OnlineApi, result.Source);
        Assert.NotNull(result.SubtitlePath);
        Assert.True(File.Exists(result.SubtitlePath));
        Assert.Equal(srtContent, await File.ReadAllTextAsync(result.SubtitlePath!));
    }

    [Fact]
    public async Task ResolveSubtitleAsync_ReturnsCancelled_WhenTokenIsCancelled()
    {
        var videoPath = Path.Combine(_tempDir, "Some.Movie.2024.mkv");
        await File.WriteAllBytesAsync(videoPath, new byte[1024]);

        var handler = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var http = new HttpClient(handler);
        var coordinator = new SubtitleCoordinator(new LocalSubtitleFinder(), new OpenSubtitlesClient(http));
        var settings = new AppSettings { PreferredSubtitleLanguage = "en", OpenSubtitlesApiKey = "key", AutoFetchSubtitles = true };

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = await coordinator.ResolveSubtitleAsync(videoPath, settings, ct: cts.Token);

        Assert.Equal(SubtitleResolutionSource.Cancelled, result.Source);
    }

    [Fact]
    public async Task ResolveSubtitleAsync_MapsUnauthorizedToError()
    {
        var videoPath = Path.Combine(_tempDir, "Some.Movie.2024.mkv");
        await File.WriteAllBytesAsync(videoPath, new byte[1024]);

        var handler = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        using var http = new HttpClient(handler);
        var coordinator = new SubtitleCoordinator(new LocalSubtitleFinder(), new OpenSubtitlesClient(http));
        var settings = new AppSettings { PreferredSubtitleLanguage = "en", OpenSubtitlesApiKey = "bad", AutoFetchSubtitles = true };

        var result = await coordinator.ResolveSubtitleAsync(videoPath, settings);

        Assert.Equal(SubtitleResolutionSource.Error, result.Source);
    }

    [Fact]
    public async Task ResolveSubtitleAsync_UsesKeyless_WhenAutoAndApiKeyMissing()
    {
        var videoPath = Path.Combine(_tempDir, "The.Matrix.1999.mkv");
        await File.WriteAllBytesAsync(videoPath, new byte[1024]);

        const string cinemetaJson = """{ "metas": [{ "id": "tt0133093", "releaseInfo": "1999" }] }""";
        const string subsJson = """
        {
          "subtitles": [
            { "id": "1", "url": "https://subs5.strem.io/1.srt", "lang": "eng", "subtitleFileName": "The.Matrix.1999.srt" }
          ]
        }
        """;
        const string srtContent = "1\n00:00:01,000 --> 00:00:02,000\nKeyless auto";

        var openSubHandler = new StubHandler(_ => throw new InvalidOperationException("OpenSubtitles should not be called"));
        var keylessHandler = new StubHandler(req =>
        {
            var uri = req.RequestUri!.OriginalString;
            if (uri.Contains("v3-cinemeta.strem.io"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(cinemetaJson, Encoding.UTF8, "application/json") });
            if (uri.Contains("opensubtitles-v3.strem.io"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(subsJson, Encoding.UTF8, "application/json") });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(srtContent, Encoding.UTF8, "text/plain") });
        });

        using var osHttp = new HttpClient(openSubHandler);
        using var kHttp = new HttpClient(keylessHandler);
        var coordinator = new SubtitleCoordinator(new LocalSubtitleFinder(), new OpenSubtitlesClient(osHttp), new StremioSubtitlesClient(kHttp));
        var settings = new AppSettings { PreferredSubtitleLanguage = "en", OpenSubtitlesApiKey = "", SubtitleProvider = "auto", AutoFetchSubtitles = true };

        var result = await coordinator.ResolveSubtitleAsync(videoPath, settings);

        Assert.Equal(SubtitleResolutionSource.OnlineApi, result.Source);
        Assert.NotNull(result.SubtitlePath);
        Assert.Equal(srtContent, await File.ReadAllTextAsync(result.SubtitlePath!));
        Assert.Equal(0, openSubHandler.Calls);
        Assert.Equal(3, keylessHandler.Calls);
    }

    [Fact]
    public async Task ResolveSubtitleAsync_UsesKeyless_WhenExplicitlySelectedEvenIfApiKeyPresent()
    {
        var videoPath = Path.Combine(_tempDir, "The.Matrix.1999.mkv");
        await File.WriteAllBytesAsync(videoPath, new byte[1024]);

        const string cinemetaJson = """{ "metas": [{ "id": "tt0133093", "releaseInfo": "1999" }] }""";
        const string subsJson = """
        {
          "subtitles": [
            { "id": "2", "url": "https://subs5.strem.io/2.srt", "lang": "eng", "subtitleFileName": "The.Matrix.1999.srt" }
          ]
        }
        """;
        const string srtContent = "1\n00:00:01,000 --> 00:00:02,000\nKeyless explicit";

        var openSubHandler = new StubHandler(_ => throw new InvalidOperationException("OpenSubtitles should not be called"));
        var keylessHandler = new StubHandler(req =>
        {
            var uri = req.RequestUri!.OriginalString;
            if (uri.Contains("v3-cinemeta.strem.io"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(cinemetaJson, Encoding.UTF8, "application/json") });
            if (uri.Contains("opensubtitles-v3.strem.io"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(subsJson, Encoding.UTF8, "application/json") });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(srtContent, Encoding.UTF8, "text/plain") });
        });

        using var osHttp = new HttpClient(openSubHandler);
        using var kHttp = new HttpClient(keylessHandler);
        var coordinator = new SubtitleCoordinator(new LocalSubtitleFinder(), new OpenSubtitlesClient(osHttp), new StremioSubtitlesClient(kHttp));
        var settings = new AppSettings { PreferredSubtitleLanguage = "en", OpenSubtitlesApiKey = "valid-key", SubtitleProvider = "keyless", AutoFetchSubtitles = true };

        var result = await coordinator.ResolveSubtitleAsync(videoPath, settings);

        Assert.Equal(SubtitleResolutionSource.OnlineApi, result.Source);
        Assert.Equal(0, openSubHandler.Calls);
        Assert.Equal(3, keylessHandler.Calls);
    }

    [Fact]
    public async Task ResolveSubtitleAsync_ReturnsApiKeyMissing_WhenOpenSubtitlesExplicitlySelectedWithoutKey()
    {
        var videoPath = Path.Combine(_tempDir, "The.Matrix.1999.mkv");
        await File.WriteAllBytesAsync(videoPath, new byte[1024]);

        var openSubHandler = new StubHandler(_ => throw new InvalidOperationException("Should not be called"));
        var keylessHandler = new StubHandler(_ => throw new InvalidOperationException("Keyless should not be called"));
        using var osHttp = new HttpClient(openSubHandler);
        using var kHttp = new HttpClient(keylessHandler);
        var coordinator = new SubtitleCoordinator(new LocalSubtitleFinder(), new OpenSubtitlesClient(osHttp), new StremioSubtitlesClient(kHttp));
        var settings = new AppSettings { PreferredSubtitleLanguage = "en", OpenSubtitlesApiKey = "", SubtitleProvider = "opensubtitles", AutoFetchSubtitles = true };

        var result = await coordinator.ResolveSubtitleAsync(videoPath, settings);

        Assert.Equal(SubtitleResolutionSource.ApiKeyMissing, result.Source);
        Assert.Equal(0, openSubHandler.Calls);
        Assert.Equal(0, keylessHandler.Calls);
    }
}
