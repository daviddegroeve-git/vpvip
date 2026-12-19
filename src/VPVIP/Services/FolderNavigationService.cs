using System.IO;

namespace VPVIP.Services;

public sealed class FolderNavigationService
{
    public static readonly HashSet<string> SupportedVideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mkv", ".mp4", ".avi", ".mov", ".wmv", ".webm", ".flv", ".m4v", ".ts", ".mpg", ".mpeg"
    };

    public string? GetAdjacentVideoFile(string currentFilePath, int offset)
    {
        if (string.IsNullOrWhiteSpace(currentFilePath) || offset == 0)
            return null;

        var directory = Path.GetDirectoryName(currentFilePath);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            return null;

        var files = Directory.EnumerateFiles(directory)
            .Where(f => SupportedVideoExtensions.Contains(Path.GetExtension(f)))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var currentIndex = files.FindIndex(f =>
            string.Equals(f, currentFilePath, StringComparison.OrdinalIgnoreCase));

        if (currentIndex < 0)
            return null;

        var targetIndex = currentIndex + offset;
        return targetIndex >= 0 && targetIndex < files.Count ? files[targetIndex] : null;
    }
}
