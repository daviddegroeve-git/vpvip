using System.IO;
using System.Security.Cryptography;
using System.Text;
using VPVIP.Models;

namespace VPVIP.Services;

public sealed class SubtitleCoordinator
{
    private readonly LocalSubtitleFinder _localFinder;
    private readonly OpenSubtitlesClient _apiClient;
    private readonly PodnapisiClient _podnapisiClient;

    public SubtitleCoordinator(
        LocalSubtitleFinder localFinder,
        OpenSubtitlesClient apiClient,
        PodnapisiClient? podnapisiClient = null)
    {
        _localFinder = localFinder;
        _apiClient = apiClient;
        _podnapisiClient = podnapisiClient ?? new PodnapisiClient();
    }

    public static SubtitleProviderKind ResolveProvider(AppSettings settings)
        => ResolveProvider(settings.SubtitleProvider, settings.OpenSubtitlesApiKey);

    public static SubtitleProviderKind ResolveProvider(string? providerSetting, string? openSubtitlesApiKey)
    {
        return SettingsService.NormalizeSubtitleProvider(providerSetting) switch
        {
            "podnapisi" => SubtitleProviderKind.Podnapisi,
            "opensubtitles" => SubtitleProviderKind.OpenSubtitles,
            _ => string.IsNullOrWhiteSpace(openSubtitlesApiKey)
                ? SubtitleProviderKind.Podnapisi
                : SubtitleProviderKind.OpenSubtitles
        };
    }

    public async Task<SubtitleResolutionResult> ResolveSubtitleAsync(
        string videoPath,
        AppSettings settings,
        IProgress<string>? statusProgress = null,
        CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested)
            return new SubtitleResolutionResult(SubtitleResolutionSource.Cancelled, null, "Cancelled.");

        statusProgress?.Report("Checking local subtitles...");
        var localSub = _localFinder.FindBestSubtitle(videoPath, settings.PreferredSubtitleLanguage);
        if (localSub is not null)
            return new SubtitleResolutionResult(SubtitleResolutionSource.LocalFile, localSub, $"Loaded local: {Path.GetFileName(localSub)}");

        if (!settings.AutoFetchSubtitles)
            return new SubtitleResolutionResult(SubtitleResolutionSource.None, null, "No local subtitles.");

        var provider = ResolveProvider(settings);
        if (provider == SubtitleProviderKind.OpenSubtitles && string.IsNullOrWhiteSpace(settings.OpenSubtitlesApiKey))
            return new SubtitleResolutionResult(SubtitleResolutionSource.ApiKeyMissing, null, "No local subtitles (set OpenSubtitles API key in Preferences).");

        statusProgress?.Report(provider == SubtitleProviderKind.Podnapisi
            ? "Searching Podnapisi..."
            : "Searching OpenSubtitles...");

        var parsed = MediaFilenameParser.Parse(videoPath);
        SubtitleSearchOutcome searchOutcome;
        if (provider == SubtitleProviderKind.Podnapisi)
        {
            searchOutcome = await _podnapisiClient.SearchAsync(
                parsed,
                settings.PreferredSubtitleLanguage,
                ct).ConfigureAwait(false);
        }
        else
        {
            string? hashHex = null;
            try
            {
                var (hash, _) = await OpenSubtitlesHasher.ComputeHashAsync(videoPath, ct).ConfigureAwait(false);
                hashHex = hash;
            }
            catch (OperationCanceledException)
            {
                return new SubtitleResolutionResult(SubtitleResolutionSource.Cancelled, null, "Cancelled.");
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
            {
                // Small or inaccessible file for hashing; fall back to filename query search.
            }

            searchOutcome = await _apiClient.SearchAsync(
                parsed,
                hashHex,
                settings.PreferredSubtitleLanguage,
                settings.OpenSubtitlesApiKey,
                ct).ConfigureAwait(false);
        }

        if (searchOutcome.Status == SubtitleSearchStatus.Cancelled)
            return new SubtitleResolutionResult(SubtitleResolutionSource.Cancelled, null, "Cancelled.");

        if (searchOutcome.Status == SubtitleSearchStatus.ApiKeyMissing)
            return new SubtitleResolutionResult(SubtitleResolutionSource.ApiKeyMissing, null, searchOutcome.ErrorMessage ?? "API key missing.");

        if (searchOutcome.Status == SubtitleSearchStatus.NoResults)
            return new SubtitleResolutionResult(SubtitleResolutionSource.None, null, searchOutcome.ErrorMessage ?? "No subtitles found.");

        if (searchOutcome.Status != SubtitleSearchStatus.Success || searchOutcome.Results.Count == 0)
            return new SubtitleResolutionResult(SubtitleResolutionSource.Error, null, searchOutcome.ErrorMessage ?? "Subtitle search failed.");

        var best = searchOutcome.Results
            .OrderByDescending(r => r.IsHashMatch)
            .ThenByDescending(r => r.DownloadCount)
            .First();

        statusProgress?.Report($"Downloading {best.FileName}...");
        var srtContent = best.Provider == SubtitleProviderKind.Podnapisi
            ? await _podnapisiClient.DownloadSubtitleAsync(best.ExternalId ?? string.Empty, ct).ConfigureAwait(false)
            : await _apiClient.DownloadSubtitleAsync(best.FileId, settings.OpenSubtitlesApiKey, ct).ConfigureAwait(false);
        if (ct.IsCancellationRequested)
            return new SubtitleResolutionResult(SubtitleResolutionSource.Cancelled, null, "Cancelled.");

        if (string.IsNullOrEmpty(srtContent))
            return new SubtitleResolutionResult(SubtitleResolutionSource.Error, null, "Failed to download subtitle.");

        try
        {
            var savedPath = await SaveSubtitleFileAsync(videoPath, settings.PreferredSubtitleLanguage, srtContent, ct).ConfigureAwait(false);
            return new SubtitleResolutionResult(SubtitleResolutionSource.OnlineApi, savedPath, $"Subtitles loaded: {Path.GetFileName(savedPath)}");
        }
        catch (OperationCanceledException)
        {
            return new SubtitleResolutionResult(SubtitleResolutionSource.Cancelled, null, "Cancelled.");
        }
    }

    public static string GetTempCachePath(string videoPath, string language)
    {
        var langTag = SanitizeFileSegment(string.IsNullOrWhiteSpace(language) ? "sub" : language.Trim().ToLowerInvariant());
        var videoStem = Path.GetFileNameWithoutExtension(videoPath);
        var dirHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(videoPath))))[..8].ToLowerInvariant();
        var tempDir = Path.Combine(Path.GetTempPath(), "VPVIP");
        Directory.CreateDirectory(tempDir);
        return Path.Combine(tempDir, $"{videoStem}.{dirHash}.{langTag}.srt");
    }

    public static async Task<string> SaveSubtitleFileAsync(
        string videoPath,
        string language,
        string content,
        CancellationToken ct = default)
    {
        var langTag = SanitizeFileSegment(string.IsNullOrWhiteSpace(language) ? "sub" : language.Trim().ToLowerInvariant());
        var videoDir = Path.GetDirectoryName(videoPath);
        var videoStem = Path.GetFileNameWithoutExtension(videoPath);
        var fileName = $"{videoStem}.{langTag}.srt";

        if (!string.IsNullOrWhiteSpace(videoDir))
        {
            var preferredPath = Path.Combine(videoDir, fileName);
            try
            {
                await File.WriteAllTextAsync(preferredPath, content, ct).ConfigureAwait(false);
                return preferredPath;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                // Fall back to temp directory if video folder is read-only.
            }
        }

        var fallbackPath = GetTempCachePath(videoPath, langTag);
        await File.WriteAllTextAsync(fallbackPath, content, ct).ConfigureAwait(false);
        return fallbackPath;
    }

    private static string SanitizeFileSegment(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(value.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "sub" : cleaned;
    }
}
