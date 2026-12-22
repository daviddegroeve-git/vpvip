using System.IO;
using System.Text.Json;
using VPVIP.Models;

namespace VPVIP.Services;

public sealed record SubtitleLanguageOption(string Code, string DisplayName)
{
    public override string ToString() => DisplayName;
}

public sealed class SettingsService
{
    public static IReadOnlyList<SubtitleLanguageOption> SubtitleLanguages { get; } =
    [
        new("en", "English"),
        new("es", "Spanish"),
        new("fr", "French"),
        new("de", "German"),
        new("it", "Italian"),
        new("pt", "Portuguese"),
        new("pt-br", "Portuguese (Brazil)"),
        new("ja", "Japanese"),
        new("ko", "Korean"),
        new("zh", "Chinese"),
        new("ar", "Arabic"),
        new("ru", "Russian"),
        new("pl", "Polish"),
        new("tr", "Turkish"),
        new("nl", "Dutch"),
        new("sv", "Swedish"),
        new("no", "Norwegian"),
        new("da", "Danish"),
        new("fi", "Finnish"),
        new("cs", "Czech"),
        new("el", "Greek"),
        new("he", "Hebrew"),
        new("hi", "Hindi"),
        new("ro", "Romanian"),
        new("uk", "Ukrainian"),
        new("vi", "Vietnamese"),
        new("th", "Thai"),
        new("id", "Indonesian")
    ];
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _settingsFilePath;
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    public SettingsService(string? settingsFilePath = null)
    {
        _settingsFilePath = string.IsNullOrWhiteSpace(settingsFilePath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "VPVIP",
                "settings.json")
            : settingsFilePath;
    }

    public AppSettings Load()
    {
        if (!File.Exists(_settingsFilePath))
            return new AppSettings();

        try
        {
            using var stream = File.OpenRead(_settingsFilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(stream, JsonOptions);
            return NormalizeSettings(settings);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    public async Task<AppSettings> LoadAsync(CancellationToken ct = default)
    {
        if (!File.Exists(_settingsFilePath))
            return new AppSettings();

        try
        {
            await using var stream = File.OpenRead(_settingsFilePath);
            var settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, JsonOptions, ct).ConfigureAwait(false);
            return NormalizeSettings(settings);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    private static AppSettings NormalizeSettings(AppSettings? settings)
    {
        if (settings is null)
            return new AppSettings();

        settings.PreferredSubtitleLanguage = string.IsNullOrWhiteSpace(settings.PreferredSubtitleLanguage)
            ? "en"
            : settings.PreferredSubtitleLanguage;
        settings.OpenSubtitlesApiKey ??= string.Empty;
        settings.SubtitleProvider = NormalizeSubtitleProvider(settings.SubtitleProvider);
        settings.Skin = SkinService.NormalizeSkinId(settings.Skin);
        settings.RecentFiles ??= [];
        settings.Shortcuts ??= [];
        settings.LastPositions ??= [];
        settings.NeverAskResumeFiles ??= [];
        settings.LastFolderFiles ??= [];
        settings.NeverAskResumeFolders ??= [];
        if (settings.SeekStepSeconds <= 0)
            settings.SeekStepSeconds = 10;
        return settings;
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken ct = default)
    {
        var snapshot = new AppSettings
        {
            HasCompletedOnboarding = settings.HasCompletedOnboarding,
            PreferredSubtitleLanguage = settings.PreferredSubtitleLanguage ?? "en",
            OpenSubtitlesApiKey = settings.OpenSubtitlesApiKey ?? string.Empty,
            SubtitleProvider = NormalizeSubtitleProvider(settings.SubtitleProvider),
            AutoFetchSubtitles = settings.AutoFetchSubtitles,
            SubtitlesBackground = settings.SubtitlesBackground,
            ShowRemainingTime = settings.ShowRemainingTime,
            SeekStepSeconds = settings.SeekStepSeconds,
            Volume = settings.Volume,
            IsMuted = settings.IsMuted,
            RememberLastPosition = settings.RememberLastPosition,
            AutoPlayNext = settings.AutoPlayNext,
            PlaylistDetached = settings.PlaylistDetached,
            Skin = SkinService.NormalizeSkinId(settings.Skin),
            RecentFiles = settings.RecentFiles is null ? [] : [.. settings.RecentFiles],
            Shortcuts = settings.Shortcuts is null ? [] : new Dictionary<string, string>(settings.Shortcuts),
            LastPositions = settings.LastPositions is null ? [] : new Dictionary<string, long>(settings.LastPositions),
            NeverAskResumeFiles = settings.NeverAskResumeFiles is null ? [] : [.. settings.NeverAskResumeFiles],
            LastFolderFiles = settings.LastFolderFiles is null ? [] : new Dictionary<string, string>(settings.LastFolderFiles),
            NeverAskResumeFolders = settings.NeverAskResumeFolders is null ? [] : [.. settings.NeverAskResumeFolders]
        };

        await _saveLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            var tempPath = $"{_settingsFilePath}.{Guid.NewGuid():N}.tmp";
            await using (var stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(stream, snapshot, JsonOptions, ct).ConfigureAwait(false);
            }

            File.Move(tempPath, _settingsFilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Non-fatal: avoid unobserved task crashes on transient disk locks.
        }
        finally
        {
            _saveLock.Release();
        }
    }

    public static string NormalizeSubtitleProvider(string? value)
    {
        return value?.Trim().ToLowerInvariant() switch
        {
            "opensubtitles" => "opensubtitles",
            "keyless" or "podnapisi" or "stremio" => "keyless",
            _ => "auto"
        };
    }
}
