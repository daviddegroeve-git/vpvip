namespace VPVIP.Services;

public static class PlaybackTimeFormatter
{
    public static string FormatTime(long ms)
    {
        var ts = TimeSpan.FromMilliseconds(Math.Max(0, ms));
        return ts.TotalHours >= 1
            ? $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}"
            : $"00:{ts.Minutes:D2}:{ts.Seconds:D2}";
    }

    public static string FormatPrimaryTime(long timeMs, long lengthMs, bool showRemaining)
    {
        var safeTimeMs = Math.Max(0, timeMs);
        if (!showRemaining || lengthMs <= 0)
            return FormatTime(safeTimeMs);

        var remainingMs = Math.Max(0, lengthMs - safeTimeMs);
        return $"-{FormatTime(remainingMs)}";
    }
}
