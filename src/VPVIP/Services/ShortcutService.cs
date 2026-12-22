using System.Windows.Input;

namespace VPVIP.Services;

public static class ShortcutIds
{
    // File
    public const string OpenFile = "File.OpenFile";
    public const string OpenFolder = "File.OpenFolder";
    public const string OpenPlaylist = "File.OpenPlaylist";
    public const string SavePlaylist = "File.SavePlaylist";
    public const string Exit = "File.Exit";

    // Edit
    public const string Preferences = "Edit.Preferences";
    public const string CopyTimestamp = "Edit.CopyTimestamp";

    // View
    public const string Fullscreen = "View.Fullscreen";
    public const string AlwaysOnTop = "View.AlwaysOnTop";
    public const string MinimalMode = "View.MinimalMode";
    public const string VideoFrame = "View.VideoFrame";
    public const string TogglePlaylist = "View.TogglePlaylist";
    public const string DetachPlaylist = "View.DetachPlaylist";

    // Playback
    public const string PlayPause = "Playback.PlayPause";
    public const string Stop = "Playback.Stop";
    public const string Rewind = "Playback.Rewind";
    public const string Forward = "Playback.Forward";
    public const string PreviousFile = "Playback.PreviousFile";
    public const string NextFile = "Playback.NextFile";
    public const string SpeedSlower = "Playback.Speed0_5x";
    public const string SpeedNormal = "Playback.Speed1_0x";
    public const string SpeedFaster = "Playback.Speed1_5x";
    public const string Speed2x = "Playback.Speed2_0x";
    public const string ResumeLastPosition = "Playback.ResumeLastPosition";
    public const string NeverResumeThisFile = "Playback.NeverResumeThisFile";
    public const string NeverResumeAnyFile = "Playback.NeverResumeAnyFile";
    public const string ToggleContinuousPlay = "Playback.ToggleContinuousPlay";

    // Audio
    public const string Mute = "Audio.Mute";
    public const string VolumeUp = "Audio.VolumeUp";
    public const string VolumeDown = "Audio.VolumeDown";

    // Subtitles
    public const string LoadSubtitleFile = "Subtitles.LoadFile";
    public const string SearchSubtitles = "Subtitles.Search";
    public const string SubtitleDelayEarlier = "Subtitles.DelayEarlier";
    public const string SubtitleDelayLater = "Subtitles.DelayLater";
    public const string SubtitleDelayReset = "Subtitles.DelayReset";
}

public sealed record ShortcutDefinition(
    string Id,
    string Section,
    string DisplayName,
    string DefaultGesture,
    bool IsCommon);

public static class ShortcutService
{
    public static IReadOnlyList<ShortcutDefinition> Catalog { get; } =
    [
        // Common functions (shown initially)
        new(ShortcutIds.PlayPause, "Playback", "Play / Pause", "Space", true),
        new(ShortcutIds.Rewind, "Playback", "Rewind (Seek Back)", "Left", true),
        new(ShortcutIds.Forward, "Playback", "Forward (Seek Ahead)", "Right", true),
        new(ShortcutIds.PreviousFile, "Playback", "Previous File in Folder", "PageUp", true),
        new(ShortcutIds.NextFile, "Playback", "Next File in Folder", "PageDown", true),
        new(ShortcutIds.VolumeUp, "Audio", "Volume Up", "Up", true),
        new(ShortcutIds.VolumeDown, "Audio", "Volume Down", "Down", true),
        new(ShortcutIds.Mute, "Audio", "Mute / Unmute", "M", true),
        new(ShortcutIds.Fullscreen, "View", "Toggle Fullscreen", "F11", true),
        new(ShortcutIds.OpenFile, "File", "Open File...", "Ctrl+O", true),
        new(ShortcutIds.LoadSubtitleFile, "Subtitles", "Load Subtitle File...", "Ctrl+L", true),
        new(ShortcutIds.SearchSubtitles, "Subtitles", "Search & Download Subtitles...", "Ctrl+Shift+S", true),

        // Advanced functions (grouped by section when Advanced is expanded)
        new(ShortcutIds.OpenFolder, "File", "Open Folder Files...", "", false),
        new(ShortcutIds.OpenPlaylist, "File", "Open Playlist (.vip)...", "", false),
        new(ShortcutIds.SavePlaylist, "File", "Save Playlist (.vip)...", "", false),
        new(ShortcutIds.Exit, "File", "Exit", "Alt+F4", false),

        new(ShortcutIds.Preferences, "Edit", "Preferences...", "Ctrl+,", false),
        new(ShortcutIds.CopyTimestamp, "Edit", "Copy Current Timestamp", "Ctrl+Shift+C", false),

        new(ShortcutIds.AlwaysOnTop, "View", "Always on Top", "T", false),
        new(ShortcutIds.MinimalMode, "View", "Minimal Mode (Hide Menu)", "Ctrl+M", false),
        new(ShortcutIds.VideoFrame, "View", "Video Frame", "Ctrl+Shift+M", false),
        new(ShortcutIds.TogglePlaylist, "View", "Show / Hide Playlist", "Ctrl+P", true),
        new(ShortcutIds.DetachPlaylist, "View", "Attach / Detach Playlist", "", false),

        new(ShortcutIds.Stop, "Playback", "Stop Playback", "S", false),
        new(ShortcutIds.SpeedSlower, "Playback", "Speed 0.5x", "", false),
        new(ShortcutIds.SpeedNormal, "Playback", "Speed 1.0x (Normal)", "", false),
        new(ShortcutIds.SpeedFaster, "Playback", "Speed 1.5x", "", false),
        new(ShortcutIds.Speed2x, "Playback", "Speed 2.0x", "", false),
        new(ShortcutIds.ResumeLastPosition, "Playback", "Resume Last Position", "R", false),
        new(ShortcutIds.NeverResumeThisFile, "Playback", "Resume Prompt: Never for This File", "", false),
        new(ShortcutIds.NeverResumeAnyFile, "Playback", "Resume Prompt: Never Show Again", "", false),
        new(ShortcutIds.ToggleContinuousPlay, "Playback", "Toggle Continuous Play (Auto-Next)", "", false),

        new(ShortcutIds.SubtitleDelayEarlier, "Subtitles", "Subtitle Delay -500 ms (Earlier)", "", false),
        new(ShortcutIds.SubtitleDelayLater, "Subtitles", "Subtitle Delay +500 ms (Later)", "", false),
        new(ShortcutIds.SubtitleDelayReset, "Subtitles", "Reset Subtitle Delay (0 ms)", "", false),
    ];

    public static string GetEffectiveGesture(string actionId, IReadOnlyDictionary<string, string>? overrides)
    {
        if (overrides is not null && overrides.TryGetValue(actionId, out var custom))
            return custom;

        var def = Catalog.FirstOrDefault(c => c.Id == actionId);
        return def?.DefaultGesture ?? string.Empty;
    }

    public static string? FormatGesture(Key key, ModifierKeys modifiers)
    {
        if (key is Key.None or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.System)
            return null;

        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");

        parts.Add(FormatKeyName(key));
        return string.Join("+", parts);
    }

    public static string? FindMatchingAction(
        Key key,
        ModifierKeys modifiers,
        IReadOnlyDictionary<string, string>? overrides)
    {
        var gesture = FormatGesture(key, modifiers);
        if (string.IsNullOrEmpty(gesture))
            return null;

        foreach (var def in Catalog)
        {
            var effective = GetEffectiveGesture(def.Id, overrides);
            if (!string.IsNullOrWhiteSpace(effective) &&
                string.Equals(effective, gesture, StringComparison.OrdinalIgnoreCase))
            {
                return def.Id;
            }
        }

        return null;
    }

    private static string FormatKeyName(Key key) => key switch
    {
        Key.OemComma => ",",
        Key.OemPeriod => ".",
        Key.OemPlus => "=",
        Key.OemMinus => "-",
        Key.OemQuestion => "/",
        Key.Oem3 => "`",
        Key.OemOpenBrackets => "[",
        Key.Oem6 => "]",
        Key.Oem5 => "\\",
        Key.Oem1 => ";",
        Key.Oem7 => "'",
        Key.Prior => "PageUp",
        Key.Next => "PageDown",
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        _ => key.ToString()
    };
}
