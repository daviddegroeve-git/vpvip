using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using VPVIP.Models;

namespace VPVIP.Services;

public sealed class PodnapisiClient
{
    private const string BaseUrl = "https://www.podnapisi.net";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(12);
    private static readonly string[] SubtitleExtensions = [".srt", ".ass", ".ssa", ".vtt", ".sub"];
    private readonly HttpClient _httpClient;

    public PodnapisiClient(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient();
    }

    public async Task<SubtitleSearchOutcome> SearchAsync(
        ParsedMediaInfo media,
        string language,
        CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested)
            return new SubtitleSearchOutcome(SubtitleSearchStatus.Cancelled, []);

        var queryParts = new List<string> { "sXML=1" };
        if (!string.IsNullOrWhiteSpace(media.Title))
            queryParts.Add($"sK={Uri.EscapeDataString(media.Title.Trim())}");
        if (!string.IsNullOrWhiteSpace(language))
            queryParts.Add($"sL={Uri.EscapeDataString(language.Trim().ToLowerInvariant())}");
        if (media.Year.HasValue)
            queryParts.Add($"sY={media.Year.Value}");
        if (media.IsEpisode && media.Season.HasValue && media.Episode.HasValue)
        {
            queryParts.Add($"sTS={media.Season.Value}");
            queryParts.Add($"sTE={media.Episode.Value}");
        }

        if (queryParts.Count == 1)
            return new SubtitleSearchOutcome(SubtitleSearchStatus.NoResults, [], "No subtitles found.");

        var url = $"{BaseUrl}/subtitles/search/old?{string.Join("&", queryParts)}";

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(RequestTimeout);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("VPVIP/1.0");

            using var response = await _httpClient.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return new SubtitleSearchOutcome(SubtitleSearchStatus.RateLimited, [], "Podnapisi rate limit reached.");
            if (!response.IsSuccessStatusCode)
                return new SubtitleSearchOutcome(SubtitleSearchStatus.Error, [], $"Podnapisi returned {(int)response.StatusCode}.");

            var xmlText = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            var candidates = ParseCandidates(xmlText);
            return candidates.Count > 0
                ? new SubtitleSearchOutcome(SubtitleSearchStatus.Success, candidates)
                : new SubtitleSearchOutcome(SubtitleSearchStatus.NoResults, [], "No subtitles found.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new SubtitleSearchOutcome(SubtitleSearchStatus.Cancelled, []);
        }
        catch (OperationCanceledException)
        {
            return new SubtitleSearchOutcome(SubtitleSearchStatus.TimedOut, [], "Subtitle search timed out.");
        }
        catch (Exception ex) when (ex is HttpRequestException or XmlException)
        {
            return new SubtitleSearchOutcome(SubtitleSearchStatus.Error, [], ex.Message);
        }
    }

    public async Task<string?> DownloadSubtitleAsync(string pid, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(pid))
            return null;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(RequestTimeout);

        try
        {
            var url = $"{BaseUrl}/subtitles/{Uri.EscapeDataString(pid.Trim())}/download";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("VPVIP/1.0");

            using var response = await _httpClient.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(timeoutCts.Token).ConfigureAwait(false);
            if (bytes.Length == 0)
                return null;

            if (bytes.Length >= 2 && bytes[0] == 0x50 && bytes[1] == 0x4B)
                return ExtractSubtitleFromZip(bytes);

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (!string.IsNullOrWhiteSpace(mediaType) &&
                (mediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase) ||
                 mediaType.Equals("application/xhtml+xml", StringComparison.OrdinalIgnoreCase) ||
                 mediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase) ||
                 mediaType.Equals("application/xml", StringComparison.OrdinalIgnoreCase) ||
                 mediaType.Equals("text/xml", StringComparison.OrdinalIgnoreCase)))
                return null;

            if (Array.IndexOf(bytes, (byte)0) >= 0)
                return null;

            var text = Encoding.UTF8.GetString(bytes);
            var trimmed = text.TrimStart();
            if (trimmed.StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("<html", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase))
                return null;

            return text;
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or InvalidDataException or NotSupportedException)
        {
            return null;
        }
    }

    private static List<SubtitleCandidate> ParseCandidates(string xmlText)
    {
        var doc = XDocument.Parse(xmlText);
        var root = doc.Root;
        if (root is null || !string.Equals(root.Name.LocalName, "results", StringComparison.OrdinalIgnoreCase))
            throw new XmlException("Unexpected XML root element from Podnapisi.");

        var results = new List<SubtitleCandidate>();
        foreach (var node in root.Elements("subtitle"))
        {
            var pid = node.Element("pid")?.Value.Trim();
            if (string.IsNullOrWhiteSpace(pid))
                continue;

            var release = node.Element("release")?.Value.Trim();
            var title = node.Element("title")?.Value.Trim();
            var fileName = !string.IsNullOrWhiteSpace(release)
                ? release
                : !string.IsNullOrWhiteSpace(title) ? title : $"podnapisi_{pid}.srt";

            var lang = node.Element("language")?.Value.Trim() ?? "";
            var downloads = double.TryParse(node.Element("downloads")?.Value.Trim(), out var d) ? d : 0;

            results.Add(new SubtitleCandidate(
                FileId: 0,
                FileName: fileName,
                Language: lang,
                DownloadCount: downloads,
                IsHashMatch: false,
                Provider: SubtitleProviderKind.Podnapisi,
                ExternalId: pid));
        }

        return results;
    }

    private static string? ExtractSubtitleFromZip(byte[] zipBytes)
    {
        try
        {
            using var ms = new MemoryStream(zipBytes);
            using var archive = new ZipArchive(ms, ZipArchiveMode.Read);
            var entry = archive.Entries.FirstOrDefault(e =>
                !string.IsNullOrWhiteSpace(e.Name) &&
                SubtitleExtensions.Any(ext => e.Name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)));

            if (entry is null)
                return null;

            using var stream = entry.Open();
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is InvalidDataException or NotSupportedException)
        {
            return null;
        }
    }
}
