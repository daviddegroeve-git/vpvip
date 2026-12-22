# Subtitles Background Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a persistent, toggleable **Subtitles Background** option that renders a dark semi-transparent background behind LibVLC subtitles to keep them readable over hardcoded subtitles.

**Architecture:** Store `SubtitlesBackground` (`bool`, default `false`) in `AppSettings`, build `LibVLC` CLI options through a small pure helper (`LibVlcOptionsBuilder`), and wire checkable **Subtitles Background** menu items in `MainWindow` that recreate `LibVLC`/`MediaPlayer` and restore playback state when toggled mid-video.

**Tech Stack:** .NET 11 (`net11.0-windows`), WPF, `LibVLCSharp` / `LibVLCSharp.WPF`, xUnit (`VPVIP.Tests`).

**Spec:** [2026-12-22-subtitles-background-design.md](file:///C:/devdav/VPVIP/docs/superpowers/specs/2026-12-22-subtitles-background-design.md)

## Global Constraints
- Target framework: `net11.0-windows` (`VPVIP` and `VPVIP.Tests`).
- Preserve existing uncommitted working-tree changes; keep all edits isolated and easy to roll back.
- LibVLC flags when `SubtitlesBackground` is enabled: `--freetype-background-opacity=190` and `--freetype-background-color=0` (in addition to `--no-video-title-show`).

## Review Focus
- `SubtitlesBackground` defaults to `false` when loading older `settings.json` files without that property.
- Toggling **Subtitles Background** while no media is loaded updates the setting and reinitializes `LibVLC` without starting playback or throwing.
- Toggling **Subtitles Background** while paused restores the video at the same timestamp in a paused state rather than auto-resuming.
- Toggling **Subtitles Background** with an external subtitle loaded via `AttachSubtitleFile` reattaches that subtitle file after `MediaPlayer` recreation.
- Disposing the previous `MediaPlayer` and `LibVLC` during live toggle detaches `VideoView.MediaPlayer` cleanly without leaking or crashing.

---

### Task 1: Add `SubtitlesBackground` setting and `LibVlcOptionsBuilder`

**Files:**
- Modify: `src/VPVIP/Models/AppSettings.cs`
- Create: `src/VPVIP/Services/LibVlcOptionsBuilder.cs`
- Create: `tests/VPVIP.Tests/Services/LibVlcOptionsBuilderTests.cs`
- Modify: `tests/VPVIP.Tests/Services/SettingsServiceTests.cs`

**Interfaces:**
- Consumes: `VPVIP.Models.AppSettings`
- Produces:
  - `bool AppSettings.SubtitlesBackground { get; set; } = false;`
  - `string[] LibVlcOptionsBuilder.Build(AppSettings settings)`

- [ ] **Step 1: Write failing tests for `LibVlcOptionsBuilder` and `AppSettings.SubtitlesBackground` persistence**

In `tests/VPVIP.Tests/Services/LibVlcOptionsBuilderTests.cs`:
```csharp
using VPVIP.Models;
using VPVIP.Services;
using Xunit;

namespace VPVIP.Tests.Services;

public sealed class LibVlcOptionsBuilderTests
{
    [Fact]
    public void Build_DefaultSettings_ExcludesFreetypeBackgroundFlags()
    {
        var options = LibVlcOptionsBuilder.Build(new AppSettings());

        Assert.Contains("--no-video-title-show", options);
        Assert.DoesNotContain(options, o => o.StartsWith("--freetype-background-", StringComparison.Ordinal));
    }

    [Fact]
    public void Build_SubtitlesBackgroundEnabled_IncludesFreetypeBackgroundFlags()
    {
        var options = LibVlcOptionsBuilder.Build(new AppSettings { SubtitlesBackground = true });

        Assert.Contains("--no-video-title-show", options);
        Assert.Contains("--freetype-background-opacity=190", options);
        Assert.Contains("--freetype-background-color=0", options);
    }
}
```
And in `tests/VPVIP.Tests/Services/SettingsServiceTests.cs`, add a test verifying `SubtitlesBackground` defaults to `false` and round-trips as `true`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test VPVIP.slnx --no-restore --filter "FullyQualifiedName~LibVlcOptionsBuilderTests|FullyQualifiedName~SettingsServiceTests"`
Expected: FAIL (missing `SubtitlesBackground` and `LibVlcOptionsBuilder`).

- [ ] **Step 3: Add `SubtitlesBackground` to `AppSettings` and implement `LibVlcOptionsBuilder.Build(AppSettings settings)`**

- In `src/VPVIP/Models/AppSettings.cs`: add `public bool SubtitlesBackground { get; set; }` (defaults to `false`).
- In `src/VPVIP/Services/LibVlcOptionsBuilder.cs`: static class with `public static string[] Build(AppSettings settings)` returning `["--no-video-title-show"]` plus `["--freetype-background-opacity=190", "--freetype-background-color=0"]` when `settings.SubtitlesBackground` is `true`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test VPVIP.slnx --no-restore`
Expected: PASS (all tests including new ones).

---

### Task 2: Wire Subtitles Background menu items and live LibVLC reinitialization in `MainWindow`

**Files:**
- Modify: `src/VPVIP/MainWindow.xaml`
- Modify: `src/VPVIP/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `AppSettings.SubtitlesBackground`, `LibVlcOptionsBuilder.Build(AppSettings)`

- [ ] **Step 1: Add checkable `Subtitles Background` menu items in `src/VPVIP/MainWindow.xaml`**

Add `<MenuItem x:Name="SubtitlesBackgroundMenuItem" Header="Subtitles _Background" IsCheckable="True" Click="SubtitlesBackgroundToggle_Click"/>` inside the `Subtitles` top menu, and `<MenuItem x:Name="ContextSubtitlesBackgroundMenuItem" Header="Subtitles Background" IsCheckable="True" Click="SubtitlesBackgroundToggle_Click"/>` inside the video `ContextMenu` -> `Subtitles` submenu.

- [ ] **Step 2: Refactor `LibVLC`/`MediaPlayer` initialization in `src/VPVIP/MainWindow.xaml.cs`**

1. In `MainWindow_Loaded`, load `_settings = await _settingsService.LoadAsync();` **before** initializing `LibVLC` so startup uses the persisted `SubtitlesBackground` setting.
2. Extract `private void InitializeLibVlcPlayer()` that creates `_libVlc = new LibVLC(LibVlcOptionsBuilder.Build(_settings))` and `_mediaPlayer` with the existing `EnableMouseInput = false`, `EnableKeyInput = false`, `EndReached`, and `Playing` handlers, and assigns `VideoView.MediaPlayer = _mediaPlayer`.
3. Update `ApplySettingsToUi()` to sync `SubtitlesBackgroundMenuItem.IsChecked` and `ContextSubtitlesBackgroundMenuItem.IsChecked` to `_settings.SubtitlesBackground`.
4. Track `_attachedSubtitlePath` when `AttachSubtitleFile` is called (and clear it on `OpenMedia`).
5. Implement `SubtitlesBackgroundToggle_Click` to toggle `_settings.SubtitlesBackground`, persist via `_settingsService.SaveAsync(_settings)`, update UI checks, and call a helper `RebuildLibVlcForSettings()` that:
   - Captures `_currentFilePath`, current playback position (`_mediaPlayer?.Time`), whether playback was active (`_mediaPlayer?.IsPlaying == true`), and `_attachedSubtitlePath`.
   - Detaches `VideoView.MediaPlayer = null`, disposes `_mediaPlayer` and `_libVlc`, and calls `InitializeLibVlcPlayer()`.
   - If `_currentFilePath` is loaded and exists, sets `_pendingSeekAfterLoadMs`, plays the media, reattaches `_attachedSubtitlePath` if present, and pauses if it was paused.

- [ ] **Step 3: Build and run the full test suite**

Run: `dotnet test VPVIP.slnx --no-restore`
Expected: Build succeeds with 0 errors and all tests pass.
