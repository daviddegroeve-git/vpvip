using System.IO;

namespace VPVIP.Services;

public sealed class LocalSubtitleFinder
{
    public static readonly HashSet<string> SupportedSubtitleExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".srt", ".ass", ".ssa", ".vtt", ".sub"
    };

    public string? FindBestSubtitle(string videoFilePath, string preferredLanguage = "en")
    {
        if (string.IsNullOrWhiteSpace(videoFilePath))
            return null;

        var directory = Path.GetDirectoryName(videoFilePath);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            return null;

        List<string> subtitleFiles;
        try
        {
            subtitleFiles = Directory.EnumerateFiles(directory)
                .Where(f => SupportedSubtitleExtensions.Contains(Path.GetExtension(f)))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            subtitleFiles = [];
        }

        if (subtitleFiles.Count == 0)
        {
            var cached = SubtitleCoordinator.GetTempCachePath(videoFilePath, preferredLanguage);
            return File.Exists(cached) ? cached : null;
        }

        var videoStem = Path.GetFileNameWithoutExtension(videoFilePath);

        // 1. Exact stem match (e.g. Movie.srt)
        var exact = subtitleFiles.FirstOrDefault(f =>
            string.Equals(Path.GetFileNameWithoutExtension(f), videoStem, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
            return exact;

        // 2. Language-tagged stem match (e.g. Movie.en.srt or Movie.eng.srt)
        var stemMatches = subtitleFiles
            .Where(f => Path.GetFileNameWithoutExtension(f)
                .StartsWith(videoStem + ".", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (stemMatches.Count > 0)
        {
            if (!string.IsNullOrWhiteSpace(preferredLanguage))
            {
                var langMatch = stemMatches.FirstOrDefault(f =>
                {
                    var suffix = Path.GetFileNameWithoutExtension(f)[(videoStem.Length + 1)..];
                    return suffix.Equals(preferredLanguage, StringComparison.OrdinalIgnoreCase)
                        || suffix.StartsWith(preferredLanguage + ".", StringComparison.OrdinalIgnoreCase)
                        || suffix.EndsWith("." + preferredLanguage, StringComparison.OrdinalIgnoreCase);
                });
                if (langMatch is not null)
                    return langMatch;
            }

            return stemMatches[0];
        }

        // 3. Single subtitle file in the same folder
        return subtitleFiles.Count == 1 ? subtitleFiles[0] : null;
    }
}
