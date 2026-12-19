using System.IO;
using System.Text.Json;
using VPVIP.Models;

namespace VPVIP.Services;

public static class PlaylistService
{
    private sealed class VipDocument
    {
        public string Format { get; set; } = "VPVIP.VeryImportantPlaylist";
        public int Version { get; set; } = 1;
        public List<VipEntry> Items { get; set; } = [];
    }

    private sealed class VipEntry
    {
        public string Path { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static async Task SaveAsync(
        string vipFilePath,
        IReadOnlyList<PlaylistItem> items,
        CancellationToken ct = default)
    {
        var doc = new VipDocument
        {
            Items = items.Select(i => new VipEntry
            {
                Path = i.FilePath,
                Title = string.IsNullOrWhiteSpace(i.Title) ? Path.GetFileName(i.FilePath) : i.Title
            }).ToList()
        };

        var dir = Path.GetDirectoryName(vipFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        await using var stream = File.Create(vipFilePath);
        await JsonSerializer.SerializeAsync(stream, doc, JsonOptions, ct).ConfigureAwait(false);
    }

    public static async Task<List<PlaylistItem>> LoadAsync(string vipFilePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(vipFilePath) || !File.Exists(vipFilePath))
            return [];

        try
        {
            await using var stream = File.OpenRead(vipFilePath);
            var doc = await JsonSerializer.DeserializeAsync<VipDocument>(stream, JsonOptions, ct).ConfigureAwait(false);
            if (doc?.Items is null)
                return [];

            return doc.Items
                .Where(e => !string.IsNullOrWhiteSpace(e.Path))
                .Select(e => new PlaylistItem(
                    e.Path,
                    string.IsNullOrWhiteSpace(e.Title) ? Path.GetFileName(e.Path) : e.Title))
                .ToList();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public static List<string> CollectVideosFromFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            return [];

        try
        {
            return Directory.EnumerateFiles(folderPath)
                .Where(f => FolderNavigationService.SupportedVideoExtensions.Contains(Path.GetExtension(f)))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
