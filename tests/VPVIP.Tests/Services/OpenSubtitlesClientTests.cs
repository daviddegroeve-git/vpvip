using System.Net;
using System.Net.Http;
using System.Text;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class OpenSubtitlesClientTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return handler(request, cancellationToken);
        }
    }

    [Fact]
    public async Task SearchAsync_ReturnsApiKeyMissing_WithoutHttpCall_WhenApiKeyEmpty()
    {
        var handler = new StubHttpMessageHandler((_, _) => throw new InvalidOperationException("Should not be called"));
        using var http = new HttpClient(handler);
        var client = new OpenSubtitlesClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("The Matrix", 1999, null, null, false), null, "en", "");

        Assert.Equal(SubtitleSearchStatus.ApiKeyMissing, result.Status);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task SearchAsync_ReturnsUnauthorized_On401()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        using var http = new HttpClient(handler);
        var client = new OpenSubtitlesClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("The Matrix", 1999, null, null, false), null, "en", "bad-key");

        Assert.Equal(SubtitleSearchStatus.Unauthorized, result.Status);
    }

    [Fact]
    public async Task SearchAsync_ReturnsRateLimited_On429()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)));
        using var http = new HttpClient(handler);
        var client = new OpenSubtitlesClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("The Matrix", 1999, null, null, false), null, "en", "key");

        Assert.Equal(SubtitleSearchStatus.RateLimited, result.Status);
    }

    [Fact]
    public async Task SearchAsync_ReturnsTimedOut_WhenHttpThrowsTaskCanceledWithoutCallerCancel()
    {
        var handler = new StubHttpMessageHandler((_, _) => throw new TaskCanceledException("Timed out"));
        using var http = new HttpClient(handler);
        var client = new OpenSubtitlesClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("The Matrix", 1999, null, null, false), null, "en", "key", CancellationToken.None);

        Assert.Equal(SubtitleSearchStatus.TimedOut, result.Status);
    }

    [Fact]
    public async Task SearchAsync_ParsesCandidates_OnValidJson()
    {
        const string json = """
        {
          "data": [
            {
              "attributes": {
                "language": "en",
                "download_count": 1234,
                "moviehash_match": true,
                "files": [
                  { "file_id": 98765, "file_name": "The.Matrix.1999.en.srt" }
                ]
              }
            }
          ]
        }
        """;

        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            }));
        using var http = new HttpClient(handler);
        var client = new OpenSubtitlesClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("The Matrix", 1999, null, null, false), "0123456789abcdef", "en", "valid-key");

        Assert.Equal(SubtitleSearchStatus.Success, result.Status);
        var candidate = Assert.Single(result.Results);
        Assert.Equal(98765, candidate.FileId);
        Assert.Equal("The.Matrix.1999.en.srt", candidate.FileName);
        Assert.Equal("en", candidate.Language);
        Assert.Equal(1234, candidate.DownloadCount);
        Assert.True(candidate.IsHashMatch);
    }

    [Fact]
    public async Task SearchAsync_HandlesNullAttributesInJson_WithoutThrowing()
    {
        const string json = """{ "data": [ { "attributes": null } ] }""";
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            }));
        using var http = new HttpClient(handler);
        var client = new OpenSubtitlesClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("Test", null, null, null, false), null, "en", "key");

        Assert.Equal(SubtitleSearchStatus.NoResults, result.Status);
    }

    [Fact]
    public async Task DownloadSubtitleAsync_ReturnsNull_WhenDownloadLinkIsNotHttpUri()
    {
        const string downloadJson = """{ "link": "/relative/bad/path" }""";
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(downloadJson, Encoding.UTF8, "application/json")
            }));
        using var http = new HttpClient(handler);
        var client = new OpenSubtitlesClient(http);

        var srt = await client.DownloadSubtitleAsync(42, "key");

        Assert.Null(srt);
    }

    [Fact]
    public async Task SearchAsync_QueriesHashWithoutTitleFirst_ThenFallsBackToQuery_WhenHashHasNoResults()
    {
        var requestedUrls = new List<string>();
        const string emptyJson = """{ "data": [] }""";
        const string queryJson = """
        {
          "data": [
            {
              "attributes": {
                "language": "en",
                "download_count": 500,
                "moviehash_match": false,
                "files": [
                  { "file_id": 54321, "file_name": "The.Matrix.1999.query.srt" }
                ]
              }
            }
          ]
        }
        """;

        var handler = new StubHttpMessageHandler((req, _) =>
        {
            var url = req.RequestUri!.OriginalString;
            requestedUrls.Add(url);
            var json = url.Contains("moviehash=", StringComparison.Ordinal) ? emptyJson : queryJson;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        });
        using var http = new HttpClient(handler);
        var client = new OpenSubtitlesClient(http);

        var result = await client.SearchAsync(
            new ParsedMediaInfo("The Matrix", 1999, null, null, false),
            "0123456789abcdef",
            "en",
            "valid-key");

        Assert.Equal(SubtitleSearchStatus.Success, result.Status);
        var candidate = Assert.Single(result.Results);
        Assert.Equal(54321, candidate.FileId);
        Assert.Equal(2, requestedUrls.Count);
        Assert.Contains("moviehash=0123456789abcdef", requestedUrls[0]);
        Assert.DoesNotContain("query=", requestedUrls[0]);
        Assert.DoesNotContain("moviehash=", requestedUrls[1]);
        Assert.Contains("query=The%20Matrix", requestedUrls[1]);
        Assert.Contains("year=1999", requestedUrls[1]);
    }
}
