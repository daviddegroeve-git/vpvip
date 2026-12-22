# Remaining Time Toggle Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the left time readout in `MainWindow` and `FullscreenOverlayWindow` clickable to toggle between elapsed (`00:06:41`) and remaining (`-01:14:19`) time, persisted in `AppSettings`.

**Architecture:** Extract time formatting into a pure static `PlaybackTimeFormatter` helper in `VPVIP.Services` and add `ShowRemainingTime` to `AppSettings`. Wire `MouseLeftButtonUp` on the left time `TextBlock` in both `MainWindow` and `FullscreenOverlayWindow` to a shared `ToggleRemainingTimeDisplay()` method on `MainWindow` that flips the setting, persists it, and refreshes the UI immediately.

**Tech Stack:** C# / .NET 11 WPF, xUnit (`tests/VPVIP.Tests`).

**Spec:** [2026-12-22-remaining-time-toggle-design.md](file:///c:/devdav/VPVIP/docs/superpowers/specs/2026-12-22-remaining-time-toggle-design.md)

## Global Constraints

- Keep the left/right split layout (`ElapsedTimeText` / `ElapsedText` on the left of the seek slider, `TotalTimeText` / `TotalText` on the right).
- Keep `MainWindow` and `FullscreenOverlayWindow` synchronized on the same `ShowRemainingTime` state.
- Persist `ShowRemainingTime` in `AppSettings`.
- Do not alter `FormatTime` output for resume prompts, status messages, or clipboard copy.
- When `lengthMs <= 0` or media is not loaded, fall back to elapsed time (`00:00:00` when stopped) instead of negative/invalid remaining time.
- Clicking the time readout must set `e.Handled = true` so it does not trigger seek or window drag gestures.

## Review Focus

- `lengthMs <= 0` with `showRemaining: true` returns elapsed time (never negative remaining time).
- `timeMs > lengthMs` with `showRemaining: true` clamps remaining to `0` (`-00:00:00`, never double-negative).
- `timeMs < 0` (LibVLC idle/stopped `-1`) clamps `timeMs` to `0` (`00:00:00`).
- Toggling while paused updates the displayed time immediately without waiting for playback.
- Toggling from `FullscreenOverlayWindow` updates both `FullscreenOverlayWindow` and `MainWindow` via the shared `_settings.ShowRemainingTime`.

---

### Task 1: Add `ShowRemainingTime` Setting and `PlaybackTimeFormatter`

**Files:**
- Modify: `src/VPVIP/Models/AppSettings.cs`
- Create: `src/VPVIP/Services/PlaybackTimeFormatter.cs`
- Create: `tests/VPVIP.Tests/Services/PlaybackTimeFormatterTests.cs`
- Modify: `tests/VPVIP.Tests/Services/SettingsServiceTests.cs`

**Interfaces:**
- Produces: `AppSettings.ShowRemainingTime` (`bool`, default `false`)
- Produces: `VPVIP.Services.PlaybackTimeFormatter.FormatTime(long ms) -> string`
- Produces: `VPVIP.Services.PlaybackTimeFormatter.FormatPrimaryTime(long timeMs, long lengthMs, bool showRemaining) -> string`

- [ ] **Step 1: Write failing tests for `PlaybackTimeFormatter` and `AppSettings.ShowRemainingTime`**

Create `tests/VPVIP.Tests/Services/PlaybackTimeFormatterTests.cs`:

```csharp
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class PlaybackTimeFormatterTests
{
    [Theory]
    [InlineData(0, "00:00:00")]
    [InlineData(-500, "00:00:00")]
    [InlineData(401_000, "00:06:41")]
    [InlineData(4_860_000, "01:21:00")]
    public void FormatTime_FormatsMilliseconds(long ms, string expected)
    {
        Assert.Equal(expected, PlaybackTimeFormatter.FormatTime(ms));
    }

    [Fact]
    public void FormatPrimaryTime_ReturnsElapsed_WhenShowRemainingIsFalse()
    {
        Assert.Equal("00:06:41", PlaybackTimeFormatter.FormatPrimaryTime(401_000, 4_860_000, showRemaining: false));
    }

    [Fact]
    public void FormatPrimaryTime_ReturnsNegativeRemaining_WhenShowRemainingIsTrue()
    {
        Assert.Equal("-01:14:19", PlaybackTimeFormatter.FormatPrimaryTime(401_000, 4_860_000, showRemaining: true));
    }

    [Fact]
    public void FormatPrimaryTime_FallsBackToElapsed_WhenLengthIsZeroOrNegative()
    {
        Assert.Equal("00:06:41", PlaybackTimeFormatter.FormatPrimaryTime(401_000, 0, showRemaining: true));
        Assert.Equal("00:00:00", PlaybackTimeFormatter.FormatPrimaryTime(-1, -1, showRemaining: true));
    }

    [Fact]
    public void FormatPrimaryTime_ClampsRemainingToZero_WhenTimeExceedsLength()
    {
        Assert.Equal("-00:00:00", PlaybackTimeFormatter.FormatPrimaryTime(5_000_000, 4_860_000, showRemaining: true));
    }
}
```

In `tests/VPVIP.Tests/Services/SettingsServiceTests.cs`, add `Assert.False(settings.ShowRemainingTime);` to `LoadAsync_ReturnsDefaults_WhenFileDoesNotExist` and `ShowRemainingTime = true` + `Assert.True(loaded.ShowRemainingTime);` to `SaveAsync_And_LoadAsync_RoundTripsSettings`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj --filter "FullyQualifiedName~PlaybackTimeFormatterTests|FullyQualifiedName~SettingsServiceTests"`
Expected: FAIL (compile error: `PlaybackTimeFormatter` and `ShowRemainingTime` do not exist).

- [ ] **Step 3: Implement `AppSettings.ShowRemainingTime` and `PlaybackTimeFormatter`**

In `src/VPVIP/Models/AppSettings.cs`, add:
`public bool ShowRemainingTime { get; set; }`

Create `src/VPVIP/Services/PlaybackTimeFormatter.cs` with:
- `public static string FormatTime(long ms)` — clamps `ms` to `>= 0` and formats `HH:MM:SS` (`$"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}"` when `ts.TotalHours >= 1`, else `$"00:{ts.Minutes:D2}:{ts.Seconds:D2}"`).
- `public static string FormatPrimaryTime(long timeMs, long lengthMs, bool showRemaining)` — clamps `timeMs` to `>= 0`; if `!showRemaining || lengthMs <= 0`, returns `FormatTime(safeTimeMs)`; otherwise computes `remainingMs = Math.Max(0, lengthMs - safeTimeMs)` and returns `$"-{FormatTime(remainingMs)}"`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj --filter "FullyQualifiedName~PlaybackTimeFormatterTests|FullyQualifiedName~SettingsServiceTests"`
Expected: PASS

- [ ] **Step 5: Commit**

Run: `git add src/VPVIP/Models/AppSettings.cs src/VPVIP/Services/PlaybackTimeFormatter.cs tests/VPVIP.Tests/Services/PlaybackTimeFormatterTests.cs tests/VPVIP.Tests/Services/SettingsServiceTests.cs && git commit -m "feat: add PlaybackTimeFormatter and ShowRemainingTime setting"`

---

### Task 2: Wire Clickable Time Toggle in `MainWindow` and `FullscreenOverlayWindow`

**Files:**
- Modify: `src/VPVIP/MainWindow.xaml`
- Modify: `src/VPVIP/MainWindow.xaml.cs`
- Modify: `src/VPVIP/Views/FullscreenOverlayWindow.xaml`
- Modify: `src/VPVIP/Views/FullscreenOverlayWindow.xaml.cs`

**Interfaces:**
- Consumes: `AppSettings.ShowRemainingTime`, `PlaybackTimeFormatter.FormatTime`, `PlaybackTimeFormatter.FormatPrimaryTime`
- Produces: `MainWindow.ToggleRemainingTimeDisplay()`

- [ ] **Step 1: Update `MainWindow.xaml` and `FullscreenOverlayWindow.xaml` left time `TextBlock`s**

In `src/VPVIP/MainWindow.xaml` on `ElapsedTimeText`:
Add `Background="Transparent"`, `Cursor="Hand"`, `ToolTip="Click to toggle elapsed / remaining time"`, and `MouseLeftButtonUp="ElapsedTimeText_MouseLeftButtonUp"`.

In `src/VPVIP/Views/FullscreenOverlayWindow.xaml` on `ElapsedText`:
Add `Background="Transparent"`, `Cursor="Hand"`, `ToolTip="Click to toggle elapsed / remaining time"`, and `MouseLeftButtonUp="ElapsedText_MouseLeftButtonUp"`.

- [ ] **Step 2: Update `MainWindow.xaml.cs` and `FullscreenOverlayWindow.xaml.cs`**

In `src/VPVIP/MainWindow.xaml.cs`:
- Extract `private void UpdateTimeDisplay()` (or have `UiTimer_Tick` call it) that computes:
  - `lengthMs = _mediaPlayer?.Length ?? 0`
  - `timeMs = Math.Max(0, _mediaPlayer?.Time ?? 0)`
  - `primary = PlaybackTimeFormatter.FormatPrimaryTime(timeMs, lengthMs, _settings.ShowRemainingTime)`
  - `total = PlaybackTimeFormatter.FormatTime(Math.Max(0, lengthMs))`
  - updates `ElapsedTimeText.Text`, `TotalTimeText.Text`, `SeekSlider.Value`, and `_overlayWindow.UpdateState(...)` when visible.
- Update `FormatTime(long ms)` in `MainWindow.xaml.cs` to delegate to `PlaybackTimeFormatter.FormatTime(ms)` so all existing callers (`ShowResumePrompt`, `SetStatus`, `Clipboard.SetText`) continue to show elapsed time unchanged.
- Add `public void ToggleRemainingTimeDisplay()`:
  - `_settings.ShowRemainingTime = !_settings.ShowRemainingTime;`
  - `_ = _settingsService.SaveAsync(_settings);`
  - If `_mediaPlayer is not null && _mediaPlayer.State != VLCState.Stopped`, call `UpdateTimeDisplay()` so paused playback updates immediately.
- Add `private void ElapsedTimeText_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)` setting `e.Handled = true;` and calling `ToggleRemainingTimeDisplay();`.

In `src/VPVIP/Views/FullscreenOverlayWindow.xaml.cs`:
- Add `private void ElapsedText_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)` setting `e.Handled = true;` and calling `_host.ToggleRemainingTimeDisplay();`.

- [ ] **Step 3: Build and run the full test suite**

Run: `dotnet test VPVIP.slnx`
Expected: Build succeeds with 0 errors and all tests in `VPVIP.Tests` pass.

- [ ] **Step 4: Commit**

Run: `git add src/VPVIP/MainWindow.xaml src/VPVIP/MainWindow.xaml.cs src/VPVIP/Views/FullscreenOverlayWindow.xaml src/VPVIP/Views/FullscreenOverlayWindow.xaml.cs && git commit -m "feat: toggle elapsed and remaining time on click"`
