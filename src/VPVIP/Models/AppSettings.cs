namespace VPVIP.Models;

public sealed class AppSettings
{
    public bool HasCompletedOnboarding { get; set; }
    public string PreferredSubtitleLanguage { get; set; } = "en";
    public string OpenSubtitlesApiKey { get; set; } = string.Empty;
    public string SubtitleProvider { get; set; } = "auto";
    public bool AutoFetchSubtitles { get; set; } = true;
    public bool SubtitlesBackground { get; set; }
    public bool ShowRemainingTime { get; set; }
    public int SeekStepSeconds { get; set; } = 10;
    public int Volume { get; set; } = 80;
    public bool IsMuted { get; set; }
    public bool RememberLastPosition { get; set; } = true;
    public bool AutoPlayNext { get; set; } = true;
    public bool PlaylistDetached { get; set; }
    public string Skin { get; set; } = "obsidian-spatial";
    public List<string> RecentFiles { get; set; } = [];
    public Dictionary<string, string> Shortcuts { get; set; } = [];
    public Dictionary<string, long> LastPositions { get; set; } = [];
    public List<string> NeverAskResumeFiles { get; set; } = [];
    public Dictionary<string, string> LastFolderFiles { get; set; } = [];
    public List<string> NeverAskResumeFolders { get; set; } = [];
}
