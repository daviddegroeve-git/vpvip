using System.Net;
using System.Net.Http;
using System.Text;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class StremioSubtitlesClientTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => handler(request, cancellationToken);
    }

    [Fact]
    public async Task SearchAsync_ResolvesImdbAndParsesSeriesSubtitles_OnValidResponse()
    {
        const string cinemetaJson = """
        {
          "metas": [
            { "id": "tt6474378", "name": "Good Girls", "releaseInfo": "2018-2021" }
          ]
        }
        """;
        const string subsJson = """
        {
          "subtitles": [
            {
              "id": "7330919",
              "url": "https://subs5.strem.io/en/download/file/1955909324",
              "lang": "eng",
              "subtitleFileName": "Good.Girls.S01E08.720p.HDTV.x264-KILLERS.srt"
            },
            {
              "id": "7330920",
              "url": "https://subs5.strem.io/es/download/file/1955909325",
              "lang": "spa",
              "subtitleFileName": "Good.Girls.S01E08.spa.srt"
            }
          ]
        }
        """;

        var requestedUrls = new List<string>();
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            var url = req.RequestUri!.OriginalString;
            requestedUrls.Add(url);
            var json = url.Contains("v3-cinemeta.strem.io") ? cinemetaJson : subsJson;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        });
        using var http = new HttpClient(handler);
        var client = new StremioSubtitlesClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("Good Girls", null, 1, 8, true), "en");

        Assert.Equal(2, requestedUrls.Count);
        Assert.Contains("catalog/series/top/search=Good%20Girls.json", requestedUrls[0]);
        Assert.Contains("subtitles/series/tt6474378:1:8.json", requestedUrls[1]);

        Assert.Equal(SubtitleSearchStatus.Success, result.Status);
        var candidate = Assert.Single(result.Results);
        Assert.Equal(SubtitleProviderKind.Keyless, candidate.Provider);
        Assert.Equal("https://subs5.strem.io/en/download/file/1955909324", candidate.ExternalId);
        Assert.Equal("Good.Girls.S01E08.720p.HDTV.x264-KILLERS.srt", candidate.FileName);
        Assert.Equal("eng", candidate.Language);
    }

    [Fact]
    public async Task SearchAsync_ReturnsNoResults_WhenCinemetaHasNoMatch()
    {
        const string cinemetaJson = """{ "metas": [] }""";
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(cinemetaJson, Encoding.UTF8, "application/json")
            }));
        using var http = new HttpClient(handler);
        var client = new StremioSubtitlesClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("Nonexistent", null, null, null, false), "en");

        Assert.Equal(SubtitleSearchStatus.NoResults, result.Status);
    }

    [Fact]
    public async Task SearchAsync_ReturnsError_OnMalformedJsonOrHtml()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<html>Error</html>", Encoding.UTF8, "text/html")
            }));
        using var http = new HttpClient(handler);
        var client = new StremioSubtitlesClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("Good Girls", null, 1, 8, true), "en");

        Assert.Equal(SubtitleSearchStatus.Error, result.Status);
    }

    [Fact]
    public async Task DownloadSubtitleAsync_ReturnsSrtText_AndRejectsHtmlOrInvalidUrl()
    {
        const string srt = "1\n00:00:01,000 --> 00:00:02,000\nHello";
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.OriginalString.Contains("bad"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<!DOCTYPE html><html></html>", Encoding.UTF8, "text/html")
                });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(srt, Encoding.UTF8, "text/plain")
            });
        });
        using var http = new HttpClient(handler);
        var client = new StremioSubtitlesClient(http);

        Assert.Equal(srt, await client.DownloadSubtitleAsync("https://subs5.strem.io/good.srt"));
        Assert.Null(await client.DownloadSubtitleAsync("https://subs5.strem.io/bad"));
        Assert.Null(await client.DownloadSubtitleAsync("/relative/path"));
    }
}
