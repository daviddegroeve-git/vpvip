using VPVIP.Models;

namespace VPVIP.Services;

public static class PlaybackPositionService
{
    private const long MinSaveThresholdMs = 5_000;
    private const long EndClearMarginMs = 5_000;

    public static bool ShouldPromptResume(AppSettings settings, string filePath, out long positionMs)
    {
        positionMs = 0;
        if (!settings.RememberLastPosition || string.IsNullOrWhiteSpace(filePath))
            return false;

        if (settings.NeverAskResumeFiles.Any(f => string.Equals(f, filePath, StringComparison.OrdinalIgnoreCase)))
            return false;

        foreach (var kvp in settings.LastPositions)
        {
            if (string.Equals(kvp.Key, filePath, StringComparison.OrdinalIgnoreCase) && kvp.Value >= MinSaveThresholdMs)
            {
                positionMs = kvp.Value;
                return true;
            }
        }

        return false;
    }

    public static void RecordPosition(AppSettings settings, string filePath, long positionMs, long lengthMs)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        var existingKey = settings.LastPositions.Keys
            .FirstOrDefault(k => string.Equals(k, filePath, StringComparison.OrdinalIgnoreCase));

        if (positionMs < MinSaveThresholdMs || (lengthMs > 0 && lengthMs - positionMs < EndClearMarginMs))
        {
            if (existingKey is not null)
                settings.LastPositions.Remove(existingKey);
            return;
        }

        if (existingKey is not null)
            settings.LastPositions.Remove(existingKey);

        settings.LastPositions[filePath] = positionMs;

        if (settings.LastPositions.Count > 200)
        {
            var oldest = settings.LastPositions.Keys.First();
            settings.LastPositions.Remove(oldest);
        }
    }

    public static void MarkNeverForFile(AppSettings settings, string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        if (!settings.NeverAskResumeFiles.Any(f => string.Equals(f, filePath, StringComparison.OrdinalIgnoreCase)))
            settings.NeverAskResumeFiles.Add(filePath);

        var existingKey = settings.LastPositions.Keys
            .FirstOrDefault(k => string.Equals(k, filePath, StringComparison.OrdinalIgnoreCase));
        if (existingKey is not null)
            settings.LastPositions.Remove(existingKey);
    }

    public static void DisableResumePrompts(AppSettings settings) => settings.RememberLastPosition = false;
}
