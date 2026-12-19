namespace VPVIP.Models;

public sealed class AppSettings
{
    public string PreferredSubtitleLanguage { get; set; } = "en";
    public string OpenSubtitlesApiKey { get; set; } = string.Empty;
    public bool AutoFetchSubtitles { get; set; } = true;
    public int SeekStepSeconds { get; set; } = 10;
    public int Volume { get; set; } = 80;
    public bool IsMuted { get; set; }
    public List<string> RecentFiles { get; set; } = [];
    public Dictionary<string, string> Shortcuts { get; set; } = [];
}
