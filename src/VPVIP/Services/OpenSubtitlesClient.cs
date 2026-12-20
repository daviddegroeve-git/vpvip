using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using VPVIP.Models;

namespace VPVIP.Services;

public sealed class OpenSubtitlesClient
{
    private const string BaseUrl = "https://api.opensubtitles.com/api/v1";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(12);
    private readonly HttpClient _httpClient;

    public OpenSubtitlesClient(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient();
    }

    public async Task<SubtitleSearchOutcome> SearchAsync(
        ParsedMediaInfo media,
        string? hashHex,
        string language,
        string? apiKey,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return new SubtitleSearchOutcome(SubtitleSearchStatus.ApiKeyMissing, [], "OpenSubtitles API key not configured.");

        if (ct.IsCancellationRequested)
            return new SubtitleSearchOutcome(SubtitleSearchStatus.Cancelled, []);

        if (!string.IsNullOrWhiteSpace(hashHex))
        {
            var hashParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(language))
                hashParts.Add($"languages={Uri.EscapeDataString(language.Trim().ToLowerInvariant())}");
            hashParts.Add($"moviehash={Uri.EscapeDataString(hashHex)}");

            var hashOutcome = await ExecuteSearchQueryAsync(hashParts, apiKey, ct).ConfigureAwait(false);
            if (hashOutcome.Status != SubtitleSearchStatus.NoResults)
                return hashOutcome;
        }

        var queryParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(language))
            queryParts.Add($"languages={Uri.EscapeDataString(language.Trim().ToLowerInvariant())}");
        if (!string.IsNullOrWhiteSpace(media.Title))
            queryParts.Add($"query={Uri.EscapeDataString(media.Title)}");
        if (media.Year.HasValue)
            queryParts.Add($"year={media.Year.Value}");
        if (media.IsEpisode && media.Season.HasValue && media.Episode.HasValue)
        {
            queryParts.Add($"season_number={media.Season.Value}");
            queryParts.Add($"episode_number={media.Episode.Value}");
        }

        var hasSearchCriteria = !string.IsNullOrWhiteSpace(media.Title) ||
                                (media.IsEpisode && media.Season.HasValue && media.Episode.HasValue);
        if (!hasSearchCriteria)
            return new SubtitleSearchOutcome(SubtitleSearchStatus.NoResults, [], "No subtitles found.");

        return await ExecuteSearchQueryAsync(queryParts, apiKey, ct).ConfigureAwait(false);
    }

    private async Task<SubtitleSearchOutcome> ExecuteSearchQueryAsync(
        IReadOnlyList<string> queryParts,
        string apiKey,
        CancellationToken ct)
    {
        var url = $"{BaseUrl}/subtitles?{string.Join("&", queryParts)}";

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(RequestTimeout);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            AddHeaders(request, apiKey);

            using var response = await _httpClient.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
                return new SubtitleSearchOutcome(SubtitleSearchStatus.Unauthorized, [], "Invalid OpenSubtitles API key.");
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return new SubtitleSearchOutcome(SubtitleSearchStatus.RateLimited, [], "OpenSubtitles rate limit reached.");
            if (!response.IsSuccessStatusCode)
                return new SubtitleSearchOutcome(SubtitleSearchStatus.Error, [], $"OpenSubtitles returned {(int)response.StatusCode}.");

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            var candidates = ParseCandidates(doc.RootElement);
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
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return new SubtitleSearchOutcome(SubtitleSearchStatus.Error, [], ex.Message);
        }
    }

    public async Task<string?> DownloadSubtitleAsync(int fileId, string? apiKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || fileId <= 0)
            return null;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(RequestTimeout);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/download");
            AddHeaders(request, apiKey);
            var payload = JsonSerializer.Serialize(new { file_id = fileId });
            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            using var response = await _httpClient.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return null;

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token).ConfigureAwait(false);
            if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                !doc.RootElement.TryGetProperty("link", out var linkProp) ||
                linkProp.ValueKind != JsonValueKind.String)
                return null;

            var downloadLink = linkProp.GetString();
            if (!Uri.TryCreate(downloadLink, UriKind.Absolute, out var downloadUri) ||
                (downloadUri.Scheme != Uri.UriSchemeHttp && downloadUri.Scheme != Uri.UriSchemeHttps))
                return null;

            using var dlReq = new HttpRequestMessage(HttpMethod.Get, downloadUri);
            dlReq.Headers.UserAgent.ParseAdd("VPVIP/1.0");
            using var dlResp = await _httpClient.SendAsync(dlReq, timeoutCts.Token).ConfigureAwait(false);
            if (!dlResp.IsSuccessStatusCode)
                return null;

            return await dlResp.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or JsonException or UriFormatException)
        {
            return null;
        }
    }

    private static void AddHeaders(HttpRequestMessage request, string apiKey)
    {
        request.Headers.TryAddWithoutValidation("Api-Key", apiKey.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.UserAgent.ParseAdd("VPVIP/1.0");
    }

    private static List<SubtitleCandidate> ParseCandidates(JsonElement root)
    {
        var results = new List<SubtitleCandidate>();
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("data", out var data) ||
            data.ValueKind != JsonValueKind.Array)
            return results;

        foreach (var item in data.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object ||
                !item.TryGetProperty("attributes", out var attrs) ||
                attrs.ValueKind != JsonValueKind.Object)
                continue;

            var lang = attrs.TryGetProperty("language", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() ?? "" : "";
            var downloads = attrs.TryGetProperty("download_count", out var d) && d.ValueKind == JsonValueKind.Number && d.TryGetDouble(out var dc) ? dc : 0;
            var hashMatch = attrs.TryGetProperty("moviehash_match", out var h) && h.ValueKind == JsonValueKind.True;

            if (!attrs.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var file in files.EnumerateArray())
            {
                if (file.ValueKind != JsonValueKind.Object ||
                    !file.TryGetProperty("file_id", out var fidProp) ||
                    fidProp.ValueKind != JsonValueKind.Number ||
                    !fidProp.TryGetInt32(out var fileId))
                    continue;
                var fileName = file.TryGetProperty("file_name", out var fnProp) && fnProp.ValueKind == JsonValueKind.String
                    ? fnProp.GetString() ?? $"sub_{fileId}.srt"
                    : $"sub_{fileId}.srt";
                results.Add(new SubtitleCandidate(fileId, fileName, lang, downloads, hashMatch));
                break;
            }
        }

        return results;
    }
}
