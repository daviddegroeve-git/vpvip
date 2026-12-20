using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class PodnapisiClientTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => handler(request, cancellationToken);
    }

    [Fact]
    public async Task SearchAsync_ParsesXmlCandidates_OnValidResponse()
    {
        const string xml = """
        <?xml version="1.0" encoding="utf-8"?>
        <results>
          <subtitle>
            <pid>abc123</pid>
            <title>The Matrix</title>
            <release>The.Matrix.1999.1080p.BluRay.x264</release>
            <language>en</language>
            <downloads>4200</downloads>
          </subtitle>
        </results>
        """;

        string? capturedUrl = null;
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            capturedUrl = req.RequestUri!.OriginalString;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml, Encoding.UTF8, "application/xml")
            });
        });
        using var http = new HttpClient(handler);
        var client = new PodnapisiClient(http);

        var result = await client.SearchAsync(
            new ParsedMediaInfo("The Matrix", 1999, 1, 2, true),
            "en");

        Assert.NotNull(capturedUrl);
        Assert.Contains("sXML=1", capturedUrl);
        Assert.Contains("sK=The%20Matrix", capturedUrl);
        Assert.Contains("sL=en", capturedUrl);
        Assert.Contains("sY=1999", capturedUrl);
        Assert.Contains("sTS=1", capturedUrl);
        Assert.Contains("sTE=2", capturedUrl);

        Assert.Equal(SubtitleSearchStatus.Success, result.Status);
        var candidate = Assert.Single(result.Results);
        Assert.Equal(SubtitleProviderKind.Podnapisi, candidate.Provider);
        Assert.Equal("abc123", candidate.ExternalId);
        Assert.Equal("The.Matrix.1999.1080p.BluRay.x264", candidate.FileName);
        Assert.Equal("en", candidate.Language);
        Assert.Equal(4200, candidate.DownloadCount);
        Assert.False(candidate.IsHashMatch);
    }

    [Fact]
    public async Task SearchAsync_ReturnsNoResults_WhenXmlHasNoSubtitles()
    {
        const string xml = """<?xml version="1.0" encoding="utf-8"?><results></results>""";
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml, Encoding.UTF8, "application/xml")
            }));
        using var http = new HttpClient(handler);
        var client = new PodnapisiClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("Unknown", null, null, null, false), "en");

        Assert.Equal(SubtitleSearchStatus.NoResults, result.Status);
        Assert.Empty(result.Results);
    }

    [Fact]
    public async Task SearchAsync_ReturnsError_OnMalformedXmlOrHtmlResponse()
    {
        const string html = "<html><body><h1>403 Forbidden</h1></body></html>";
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(html, Encoding.UTF8, "text/html")
            }));
        using var http = new HttpClient(handler);
        var client = new PodnapisiClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("The Matrix", 1999, null, null, false), "en");

        Assert.Equal(SubtitleSearchStatus.Error, result.Status);
    }

    [Fact]
    public async Task SearchAsync_ReturnsRateLimited_On429()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)));
        using var http = new HttpClient(handler);
        var client = new PodnapisiClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("The Matrix", 1999, null, null, false), "en");

        Assert.Equal(SubtitleSearchStatus.RateLimited, result.Status);
    }

    [Fact]
    public async Task SearchAsync_ReturnsTimedOut_WhenHttpThrowsTaskCanceledWithoutCallerCancel()
    {
        var handler = new StubHttpMessageHandler((_, _) => throw new TaskCanceledException("Timed out"));
        using var http = new HttpClient(handler);
        var client = new PodnapisiClient(http);

        var result = await client.SearchAsync(new ParsedMediaInfo("The Matrix", 1999, null, null, false), "en", CancellationToken.None);

        Assert.Equal(SubtitleSearchStatus.TimedOut, result.Status);
    }

    [Fact]
    public async Task DownloadSubtitleAsync_ExtractsSrtFromZipPayload()
    {
        const string expectedSrt = "1\n00:00:01,000 --> 00:00:02,000\nHello from Podnapisi";
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var readme = archive.CreateEntry("readme.txt");
            using (var w = new StreamWriter(readme.Open(), Encoding.UTF8))
                w.Write("ignored");

            var srtEntry = archive.CreateEntry("movie.srt");
            using (var w = new StreamWriter(srtEntry.Open(), Encoding.UTF8))
                w.Write(expectedSrt);
        }
        var zipBytes = ms.ToArray();

        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(zipBytes)
            }));
        using var http = new HttpClient(handler);
        var client = new PodnapisiClient(http);

        var content = await client.DownloadSubtitleAsync("abc123");

        Assert.Equal(expectedSrt, content);
    }

    [Fact]
    public async Task DownloadSubtitleAsync_ReturnsPlainText_WhenPayloadIsNotZip()
    {
        const string srt = "1\n00:00:01,000 --> 00:00:02,000\nPlain text sub";
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(srt, Encoding.UTF8, "text/plain")
            }));
        using var http = new HttpClient(handler);
        var client = new PodnapisiClient(http);

        var content = await client.DownloadSubtitleAsync("abc123");

        Assert.Equal(srt, content);
    }

    [Fact]
    public async Task DownloadSubtitleAsync_ReturnsNull_OnCorruptZipPayload()
    {
        var corruptZip = new byte[] { 0x50, 0x4B, 0x03, 0x04, 0xFF, 0x00, 0x11 };
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(corruptZip)
            }));
        using var http = new HttpClient(handler);
        var client = new PodnapisiClient(http);

        var content = await client.DownloadSubtitleAsync("abc123");

        Assert.Null(content);
    }

    [Fact]
    public async Task DownloadSubtitleAsync_ReturnsNull_WhenHtmlErrorPageReturnedWith200()
    {
        const string html = "<!DOCTYPE html><html><body>Cloudflare challenge</body></html>";
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(html, Encoding.UTF8, "text/html")
            }));
        using var http = new HttpClient(handler);
        var client = new PodnapisiClient(http);

        var content = await client.DownloadSubtitleAsync("abc123");

        Assert.Null(content);
    }

    [Fact]
    public async Task DownloadSubtitleAsync_ReturnsNull_WhenNonZipBinaryPayloadReturned()
    {
        var rarBytes = new byte[] { 0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x00, 0x01 };
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(rarBytes)
            }));
        using var http = new HttpClient(handler);
        var client = new PodnapisiClient(http);

        var content = await client.DownloadSubtitleAsync("abc123");

        Assert.Null(content);
    }
}
