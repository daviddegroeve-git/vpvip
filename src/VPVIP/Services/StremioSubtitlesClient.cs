using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using VPVIP.Models;

namespace VPVIP.Services;

public sealed class StremioSubtitlesClient
{
    private const string CinemetaBaseUrl = "https://v3-cinemeta.strem.io";
    private const string SubtitlesBaseUrl = "https://opensubtitles-v3.strem.io";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(12);
    private readonly HttpClient _httpClient;

    public StremioSubtitlesClient(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient();
    }

    public async Task<SubtitleSearchOutcome> SearchAsync(
        ParsedMediaInfo media,
        string language,
        string? hashHex = null,
        CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested)
            return new SubtitleSearchOutcome(SubtitleSearchStatus.Cancelled, []);

        if (string.IsNullOrWhiteSpace(media.Title))
            return new SubtitleSearchOutcome(SubtitleSearchStatus.NoResults, [], "No subtitles found.");

        var isSeries = media.IsEpisode && media.Season.HasValue && media.Episode.HasValue;
        var mediaType = isSeries ? "series" : "movie";

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(RequestTimeout);

        try
        {
            var imdbId = await ResolveImdbIdAsync(mediaType, media.Title.Trim(), media.Year, timeoutCts.Token).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(imdbId))
                return new SubtitleSearchOutcome(SubtitleSearchStatus.NoResults, [], "No subtitles found.");

            var videoId = isSeries
                ? $"{Uri.EscapeDataString(imdbId)}:{media.Season!.Value}:{media.Episode!.Value}"
                : Uri.EscapeDataString(imdbId);

            var subsUrl = string.IsNullOrWhiteSpace(hashHex)
                ? $"{SubtitlesBaseUrl}/subtitles/{mediaType}/{videoId}.json"
                : $"{SubtitlesBaseUrl}/subtitles/{mediaType}/{videoId}/videoHash={Uri.EscapeDataString(hashHex)}.json";

            using var request = new HttpRequestMessage(HttpMethod.Get, subsUrl);
            request.Headers.UserAgent.ParseAdd("VPVIP/1.0");

            using var response = await _httpClient.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return new SubtitleSearchOutcome(SubtitleSearchStatus.RateLimited, [], "Subtitle service rate limit reached.");
            if (!response.IsSuccessStatusCode)
                return new SubtitleSearchOutcome(SubtitleSearchStatus.Error, [], $"Subtitle service returned {(int)response.StatusCode}.");

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            var candidates = ParseCandidates(doc.RootElement, language);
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

    public async Task<string?> DownloadSubtitleAsync(string downloadUrl, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return null;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(RequestTimeout);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd("VPVIP/1.0");

            using var response = await _httpClient.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(timeoutCts.Token).ConfigureAwait(false);
            if (bytes.Length == 0 || Array.IndexOf(bytes, (byte)0) >= 0)
                return null;

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (!string.IsNullOrWhiteSpace(mediaType) &&
                (mediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase) ||
                 mediaType.Equals("application/xhtml+xml", StringComparison.OrdinalIgnoreCase) ||
                 mediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase) ||
                 mediaType.Equals("application/xml", StringComparison.OrdinalIgnoreCase) ||
                 mediaType.Equals("text/xml", StringComparison.OrdinalIgnoreCase)))
                return null;

            var text = Encoding.UTF8.GetString(bytes);
            var trimmed = text.TrimStart();
            if (trimmed.StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("<html", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase))
                return null;

            return text;
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException)
        {
            return null;
        }
    }

    private async Task<string?> ResolveImdbIdAsync(string mediaType, string title, int? year, CancellationToken ct)
    {
        var searchUrl = $"{CinemetaBaseUrl}/catalog/{mediaType}/top/search={Uri.EscapeDataString(title)}.json";
        using var req = new HttpRequestMessage(HttpMethod.Get, searchUrl);
        req.Headers.UserAgent.ParseAdd("VPVIP/1.0");

        using var resp = await _httpClient.SendAsync(req, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            return null;

        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);

        if (doc.RootElement.ValueKind != JsonValueKind.Object ||
            !doc.RootElement.TryGetProperty("metas", out var metas) ||
            metas.ValueKind != JsonValueKind.Array)
            return null;

        string? firstId = null;
        foreach (var meta in metas.EnumerateArray())
        {
            if (meta.ValueKind != JsonValueKind.Object ||
                !meta.TryGetProperty("id", out var idProp) ||
                idProp.ValueKind != JsonValueKind.String)
                continue;

            var id = idProp.GetString();
            if (string.IsNullOrWhiteSpace(id) || !id.StartsWith("tt", StringComparison.OrdinalIgnoreCase))
                continue;

            firstId ??= id;

            if (year.HasValue &&
                meta.TryGetProperty("releaseInfo", out var relProp) &&
                relProp.ValueKind == JsonValueKind.String &&
                (relProp.GetString()?.StartsWith(year.Value.ToString(), StringComparison.Ordinal) == true))
            {
                return id;
            }
        }

        return firstId;
    }

    private static List<SubtitleCandidate> ParseCandidates(JsonElement root, string language)
    {
        var results = new List<SubtitleCandidate>();
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("subtitles", out var subs) ||
            subs.ValueKind != JsonValueKind.Array)
            return results;

        var filterLang = language?.Trim().ToLowerInvariant() ?? string.Empty;

        foreach (var item in subs.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;

            var url = item.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
            if (string.IsNullOrWhiteSpace(url))
                continue;

            var lang = item.TryGetProperty("lang", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() ?? "" : "";
            if (!string.IsNullOrWhiteSpace(filterLang) && !MatchesLanguage(lang, filterLang))
                continue;

            var fileName = item.TryGetProperty("subtitleFileName", out var fn) && fn.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(fn.GetString())
                ? fn.GetString()!
                : item.TryGetProperty("movieReleaseName", out var mr) && mr.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(mr.GetString())
                    ? mr.GetString()!
                    : "subtitle.srt";

            results.Add(new SubtitleCandidate(
                FileId: 0,
                FileName: fileName,
                Language: lang,
                DownloadCount: 0,
                IsHashMatch: false,
                Provider: SubtitleProviderKind.Keyless,
                ExternalId: url));
        }

        return results;
    }

    private static bool MatchesLanguage(string itemLang, string filterLang)
    {
        var normItem = itemLang.Trim().ToLowerInvariant();
        if (normItem == filterLang)
            return true;

        return filterLang switch
        {
            "en" => normItem is "eng" or "english",
            "es" => normItem is "spa" or "spanish",
            "fr" => normItem is "fre" or "fra" or "french",
            "de" => normItem is "ger" or "deu" or "german",
            "pt" => normItem is "por" or "pob" or "portuguese",
            "it" => normItem is "ita" or "italian",
            "ru" => normItem is "rus" or "russian",
            "ja" => normItem is "jpn" or "japanese",
            "ko" => normItem is "kor" or "korean",
            "zh" => normItem is "chi" or "zho" or "chinese",
            "ar" => normItem is "ara" or "arabic",
            "tr" => normItem is "tur" or "turkish",
            "pl" => normItem is "pol" or "polish",
            "nl" => normItem is "dut" or "nld" or "dutch",
            "sv" => normItem is "swe" or "swedish",
            "no" => normItem is "nor" or "norwegian",
            "da" => normItem is "dan" or "danish",
            "fi" => normItem is "fin" or "finnish",
            "he" => normItem is "heb" or "hebrew",
            "hi" => normItem is "hin" or "hindi",
            "ro" => normItem is "rum" or "ron" or "romanian",
            "el" => normItem is "gre" or "ell" or "greek",
            "cs" => normItem is "cze" or "ces" or "czech",
            "hu" => normItem is "hun" or "hungarian",
            "uk" => normItem is "ukr" or "ukrainian",
            "vi" => normItem is "vie" or "vietnamese",
            "id" => normItem is "ind" or "indonesian",
            "th" => normItem is "tha" or "thai",
            _ => false
        };
    }
}
