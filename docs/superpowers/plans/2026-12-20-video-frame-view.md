# Video Frame View Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a **Video Frame** view mode that displays only the video inside a minimal 1px resizable frame, reuses the auto-hiding floating overlay bar with a View switcher button, and supports dragging anywhere on the video to move the window while preserving 10s click-to-seek and double-click fullscreen.

**Architecture:** Unify `Normal`, `Minimal`, and `VideoFrame` under a single `WindowViewMode` enum on `MainWindow` with `Fullscreen` layered orthogonally on top. Reuse `FullscreenOverlayWindow` whenever `IsFullscreen || CurrentViewMode == WindowViewMode.VideoFrame`, and use a small testable `VideoPointerGestureTracker` across `VideoOverlay`, `LeftSeekZone`, and `RightSeekZone` to distinguish click-to-seek from drag-to-move.

**Tech Stack:** .NET 8 / WPF (`VPVIP`), xUnit (`VPVIP.Tests`)

**Spec:** [2026-12-20-video-frame-view-design.md](file:///c:/devdav/VPVIP/docs/superpowers/specs/2026-12-20-video-frame-view-design.md)

## Global Constraints

- Minimal 1px border frame (`BorderSubtle`) in `VideoFrame` mode; `0` border thickness in `Normal`, `Minimal`, and `Fullscreen`.
- `WindowChrome.CaptionHeight` is `0` in `VideoFrame` mode (`32` in `Normal` and `Minimal`) while `ResizeBorderThickness="6"` remains active for edge resizing.
- Entering `Fullscreen` removes the minimal frame; exiting `Fullscreen` restores the previous `WindowViewMode`.
- Left-click-and-drag anywhere on the video (including `VideoOverlay`, `LeftSeekZone`, `RightSeekZone`, and the top 32px) moves the window in `VideoFrame` mode, while click-without-drag preserves 10s seek on the seek zones and double-click toggles `Fullscreen`.
- `FullscreenOverlayWindow` auto-hides in both `VideoFrame` and `Fullscreen` modes and includes a **View** button to switch between `Normal`, `Minimal`, and `VideoFrame`.

## Review Focus

- **Drag threshold vs. accidental seek:** Moving the mouse past `MinimumHorizontalDragDistance` / `MinimumVerticalDragDistance` on `LeftSeekZone` or `RightSeekZone` must trigger `DragMove()` and suppress the seek on release.
- **Double-click during drag tracking:** `e.ClickCount == 2` in `VideoFrame` mode must toggle Fullscreen immediately without starting a drag or firing a stray seek.
- **Mouse release outside the zone:** If the user presses on a seek zone and releases outside or loses capture, `VideoPointerGestureTracker` must reset cleanly without firing a seek on the next click.
- **Fullscreen round-trip from VideoFrame:** Entering `Fullscreen` from `VideoFrame` must hide the 1px frame and show `⛶ Exit`; exiting `Fullscreen` must restore `VideoFrame` (1px frame, `CaptionHeight = 0`, `⛶ Fullscreen` on the overlay bar).
- **View switching while Fullscreen:** Picking `Normal`, `Minimal`, or `VideoFrame` from the floating bar's **View** menu while in `Fullscreen` must exit `Fullscreen` and apply the chosen view cleanly.

---

### Task 1: View Mode Enum & Shortcut Registration

**Files:**
- Create: `src/VPVIP/Models/WindowViewMode.cs`
- Modify: `src/VPVIP/Services/ShortcutService.cs`
- Test: `tests/VPVIP.Tests/Services/ShortcutServiceTests.cs`

**Interfaces:**
- Produces:
  - `VPVIP.Models.WindowViewMode` (`Normal`, `Minimal`, `VideoFrame`)
  - `ShortcutIds.VideoFrame` (`"View.VideoFrame"`) with default gesture `"Ctrl+Shift+M"`

- [ ] **Step 1: Write the failing test in `tests/VPVIP.Tests/Services/ShortcutServiceTests.cs`**

```csharp
[Fact]
public void FindMatchingAction_ResolvesVideoFrameShortcut()
{
    var overrides = new Dictionary<string, string>();
    Assert.Equal(
        ShortcutIds.VideoFrame,
        ShortcutService.FindMatchingAction(Key.M, ModifierKeys.Control | ModifierKeys.Shift, overrides));
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests\VPVIP.Tests\VPVIP.Tests.csproj --filter "FullyQualifiedName~FindMatchingAction_ResolvesVideoFrameShortcut"`
Expected: FAIL with compile error (`ShortcutIds` does not contain a definition for `VideoFrame`).

- [ ] **Step 3: Create `WindowViewMode` in `src/VPVIP/Models/WindowViewMode.cs` and add `ShortcutIds.VideoFrame` in `src/VPVIP/Services/ShortcutService.cs`**

- Define `public enum WindowViewMode { Normal, Minimal, VideoFrame }` in `VPVIP.Models`.
- Add `public const string VideoFrame = "View.VideoFrame";` under `// View` in `ShortcutIds`.
- Add `new(ShortcutIds.VideoFrame, "View", "Video Frame", "Ctrl+Shift+M", false)` to `ShortcutService.Catalog` right after `MinimalMode`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests\VPVIP.Tests\VPVIP.Tests.csproj --filter "FullyQualifiedName~ShortcutServiceTests"`
Expected: PASS (all `ShortcutServiceTests` pass).

- [ ] **Step 5: Commit**

```bash
git add src/VPVIP/Models/WindowViewMode.cs src/VPVIP/Services/ShortcutService.cs tests/VPVIP.Tests/Services/ShortcutServiceTests.cs
git commit -m "feat: add WindowViewMode enum and VideoFrame shortcut"
```

---

### Task 2: Video Pointer Gesture Tracker (Click vs. Drag)

**Files:**
- Create: `src/VPVIP/Services/VideoPointerGestureTracker.cs`
- Test: `tests/VPVIP.Tests/Services/VideoPointerGestureTrackerTests.cs`

**Interfaces:**
- Produces:
  - `VideoPointerGestureTracker(double minDragX, double minDragY)`
  - `void BeginPress(Point position)`
  - `bool ShouldStartDrag(Point currentPosition)` (returns `true` once when movement exceeds threshold, then marks dragged)
  - `bool CompleteClick()` (returns `true` only if a press was active and did not drag; resets state)
  - `void Cancel()` (resets state)

- [ ] **Step 1: Write the failing tests in `tests/VPVIP.Tests/Services/VideoPointerGestureTrackerTests.cs`**

Cover the Review Focus cases:
- `CompleteClick_ReturnsTrue_WhenMovedWithinThreshold`
- `ShouldStartDrag_ReturnsTrueOnce_AndSuppressesClick_WhenMovedPastThreshold`
- `Cancel_ResetsActivePress_SoSubsequentReleaseDoesNotClick`

```csharp
using System.Windows;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class VideoPointerGestureTrackerTests
{
    [Fact]
    public void CompleteClick_ReturnsTrue_WhenMovedWithinThreshold()
    {
        var tracker = new VideoPointerGestureTracker(4, 4);
        tracker.BeginPress(new Point(100, 100));

        Assert.False(tracker.ShouldStartDrag(new Point(102, 103)));
        Assert.True(tracker.CompleteClick());
        Assert.False(tracker.CompleteClick());
    }

    [Fact]
    public void ShouldStartDrag_ReturnsTrueOnce_AndSuppressesClick_WhenMovedPastThreshold()
    {
        var tracker = new VideoPointerGestureTracker(4, 4);
        tracker.BeginPress(new Point(100, 100));

        Assert.True(tracker.ShouldStartDrag(new Point(110, 100)));
        Assert.False(tracker.ShouldStartDrag(new Point(120, 100)));
        Assert.False(tracker.CompleteClick());
    }

    [Fact]
    public void Cancel_ResetsActivePress_SoSubsequentReleaseDoesNotClick()
    {
        var tracker = new VideoPointerGestureTracker(4, 4);
        tracker.BeginPress(new Point(50, 50));
        tracker.Cancel();

        Assert.False(tracker.ShouldStartDrag(new Point(80, 80)));
        Assert.False(tracker.CompleteClick());
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests\VPVIP.Tests\VPVIP.Tests.csproj --filter "FullyQualifiedName~VideoPointerGestureTrackerTests"`
Expected: FAIL with compile error (`VideoPointerGestureTracker` not found).

- [ ] **Step 3: Implement `VideoPointerGestureTracker` in `src/VPVIP/Services/VideoPointerGestureTracker.cs`**

Track `_isPressed` and `_hasDragged` around `_pressPoint`; `ShouldStartDrag` checks `Math.Abs(dx) >= _minDragX || Math.Abs(dy) >= _minDragY`, sets `_hasDragged = true`, and returns `true` only on that transition.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests\VPVIP.Tests\VPVIP.Tests.csproj --filter "FullyQualifiedName~VideoPointerGestureTrackerTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/VPVIP/Services/VideoPointerGestureTracker.cs tests/VPVIP.Tests/Services/VideoPointerGestureTrackerTests.cs
git commit -m "feat: add VideoPointerGestureTracker for click vs drag-to-move"
```

---

### Task 3: Floating Overlay Bar View Switcher & Dynamic Fullscreen Button

**Files:**
- Modify: `src/VPVIP/Views/FullscreenOverlayWindow.xaml`
- Modify: `src/VPVIP/Views/FullscreenOverlayWindow.xaml.cs`

**Interfaces:**
- Consumes: `WindowViewMode` (`VPVIP.Models`), `MainWindow.SetViewMode(WindowViewMode)` (stubbed/added in Task 4, or declared in `MainWindow` in Task 4 — implement Task 3 & 4 together before building, or add `SetViewMode` signature in Task 4)
- Produces:
  - `FullscreenOverlayWindow.UpdateViewState(WindowViewMode viewMode, bool isFullscreen)`

- [ ] **Step 1: Update `src/VPVIP/Views/FullscreenOverlayWindow.xaml`**

In the right `StackPanel` (`Grid.Column="2"`):
- Add `<Button x:Name="ViewBtn" Content="🗔 View" Style="{StaticResource TransportButtonStyle}" Click="View_Click" ToolTip="Switch view mode"/>` before the Fullscreen button.
- Give the Fullscreen button `x:Name="FullscreenBtn"` and `ToolTip="Toggle Fullscreen (F11)"`.

- [ ] **Step 2: Update `src/VPVIP/Views/FullscreenOverlayWindow.xaml.cs`**

- Add `UpdateViewState(WindowViewMode viewMode, bool isFullscreen)`:
  - Sets `FullscreenBtn.Content = isFullscreen ? "⛶ Exit" : "⛶ Fullscreen";`
  - Stores `_currentViewMode` and `_isFullscreen` so the View menu highlights the active mode.
- Implement `View_Click(object sender, RoutedEventArgs e)`:
  - Builds/opens a `ContextMenu` anchored to `ViewBtn` (`PlacementTarget = ViewBtn`, `Placement = PlacementMode.Top`) with three checkable items:
    - **Normal** (`WindowViewMode.Normal`)
    - **Minimal Mode** (`WindowViewMode.Minimal`)
    - **Video Frame** (`WindowViewMode.VideoFrame`)
  - Clicking an item calls `_host.SelectViewFromOverlay(mode)` (which exits fullscreen if active and applies `mode`).

- [ ] **Step 3: Defer build/commit until Task 4 wires `MainWindow.SelectViewFromOverlay` (or proceed directly to Task 4)**

---

### Task 4: Unified `WindowViewMode`, Minimal Frame, Floating Bar & Drag-to-Move in `MainWindow`

**Files:**
- Modify: `src/VPVIP/MainWindow.xaml`
- Modify: `src/VPVIP/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `WindowViewMode`, `VideoPointerGestureTracker`, `ShortcutIds.VideoFrame`, `FullscreenOverlayWindow.UpdateViewState(WindowViewMode, bool)`
- Produces:
  - `public WindowViewMode CurrentViewMode { get; private set; }`
  - `public void SetViewMode(WindowViewMode mode)`
  - `public void SelectViewFromOverlay(WindowViewMode mode)`

- [ ] **Step 1: Update `src/VPVIP/MainWindow.xaml`**

1. On `<Window>`: add `LocationChanged="Window_LocationChanged"` and `SizeChanged="Window_SizeChanged"`.
2. Wrap `RootGrid` in `<Border x:Name="WindowFrameBorder" BorderBrush="{StaticResource BorderSubtle}" BorderThickness="0">` (or place `WindowFrameBorder` as the outer container of `RootGrid`).
3. In `_View` menu and `VideoOverlay.ContextMenu`:
   - Add `<MenuItem x:Name="VideoFrameMenuItem" Header="Video _Frame" InputGestureText="Ctrl+Shift+M" IsCheckable="True" Click="VideoFrame_Click"/>` right after `MinimalModeMenuItem` (and in `VideoOverlay.ContextMenu` as `ContextVideoFrameMenuItem`).
4. On `VideoOverlay`, `LeftSeekZone`, and `RightSeekZone`:
   - Wire `MouseMove="VideoPointer_MouseMove"`, `MouseLeftButtonUp="VideoPointer_MouseLeftButtonUp"`, and `LostMouseCapture="VideoPointer_LostMouseCapture"` (alongside their existing `MouseLeftButtonDown` handlers).

- [ ] **Step 2: Refactor view mode & fullscreen handling in `src/VPVIP/MainWindow.xaml.cs`**

1. Replace standalone `MinimalModeMenuItem.IsChecked` checks with `CurrentViewMode` (`WindowViewMode.Normal` default) and `UsesFloatingOverlay` (`_isFullscreen || CurrentViewMode == WindowViewMode.VideoFrame`):
   - `SetViewMode(WindowViewMode mode)`:
     - Updates `CurrentViewMode = mode`, `MinimalModeMenuItem.IsChecked = mode == WindowViewMode.Minimal`, `VideoFrameMenuItem.IsChecked = mode == WindowViewMode.VideoFrame`, and `ContextVideoFrameMenuItem.IsChecked` (if named).
     - Stops `_minimalMenuHideTimer` and `_fullscreenPlaylistHideTimer`.
     - If `_isFullscreen`: keeps fullscreen chrome/bars hidden and returns (the mode is remembered for when fullscreen exits).
     - Applies non-fullscreen state:
       - `TopMenuBar.Visibility = mode == WindowViewMode.Normal ? Visibility.Visible : Visibility.Collapsed`
       - `BottomControlBar.Visibility = mode == WindowViewMode.VideoFrame ? Visibility.Collapsed : Visibility.Visible`
       - `WindowFrameBorder.BorderThickness = mode == WindowViewMode.VideoFrame ? new Thickness(1) : new Thickness(0)`
       - Sets `WindowChrome.CaptionHeight` to `mode == WindowViewMode.VideoFrame ? 0 : 32` (preserving `ResizeBorderThickness = 6`).
       - If `mode == WindowViewMode.VideoFrame`: ensures `_overlayWindow` is created, calls `PositionOverlay()`, `UpdateOverlayViewState()`, `ShowAnimated()`, and starts `_overlayHideTimer`. Otherwise hides `_overlayWindow` and resets cursor.
   - `SelectViewFromOverlay(WindowViewMode mode)`:
     - If `_isFullscreen`, calls `ToggleFullscreen()` first, then `SetViewMode(mode)`.
   - `MinimalMode_Click` / `ContextMinimalMode_Click`: toggles between `WindowViewMode.Minimal` and `WindowViewMode.Normal`.
   - `VideoFrame_Click` / `ContextVideoFrame_Click`: toggles between `WindowViewMode.VideoFrame` and `WindowViewMode.Normal`.
   - `ShortcutIds.MinimalMode` / `ShortcutIds.VideoFrame`: toggle `Minimal` / `VideoFrame` via `SetViewMode`.
2. Update `ToggleFullscreen()`:
   - Entering fullscreen: sets `WindowFrameBorder.BorderThickness = new Thickness(0)` and calls `_overlayWindow.UpdateViewState(CurrentViewMode, true)`.
   - Exiting fullscreen: calls `SetViewMode(CurrentViewMode)` so `TopMenuBar`, `BottomControlBar`, `WindowFrameBorder`, `WindowChrome`, and `_overlayWindow` all restore cleanly for `CurrentViewMode`.
3. Update floating overlay lifecycle:
   - `_overlayHideTimer.Tick`: hides `_overlayWindow` when `UsesFloatingOverlay && !_overlayWindow.IsMouseOver`; only calls `SetVideoCursorHidden(true)` when `_isFullscreen` (keep cursor visible in `VideoFrame` mode so dragging/resizing stays easy).
   - `Window_MouseMove`: when `UsesFloatingOverlay && _overlayWindow is not null`, repositions and shows `_overlayWindow` and restarts `_overlayHideTimer` (only unhiding cursor if `_isFullscreen`).
   - `Window_LocationChanged` & `Window_SizeChanged`: when `CurrentViewMode == WindowViewMode.VideoFrame && !_isFullscreen`, calls `PositionOverlay()`.
   - `UiTimer_Tick`: updates `_overlayWindow.UpdateState(...)` when `UsesFloatingOverlay && _overlayWindow is not null && _overlayWindow.IsVisible`.
   - `TopMenuHoverZone_MouseEnter` / `TopMenuBar_MouseLeave` / `_minimalMenuHideTimer`: active only when `CurrentViewMode == WindowViewMode.Minimal && !_isFullscreen`.
4. Wire `VideoPointerGestureTracker` in `MainWindow.xaml.cs`:
   - Instantiate `_pointerTracker = new VideoPointerGestureTracker(SystemParameters.MinimumHorizontalDragDistance, SystemParameters.MinimumVerticalDragDistance);` and track `_pendingPointerTarget` (`None`, `Surface`, `LeftSeek`, `RightSeek`).
   - On `MouseLeftButtonDown` (`VideoSurface_MouseLeftButtonDown`, `LeftSeekZone_MouseLeftButtonDown`, `RightSeekZone_MouseLeftButtonDown`):
     - If `e.ClickCount == 2`: `_pointerTracker.Cancel(); ToggleFullscreen(); e.Handled = true; return;`
     - If `CurrentViewMode == WindowViewMode.VideoFrame && !_isFullscreen`: record `_pendingPointerTarget`, call `_pointerTracker.BeginPress(e.GetPosition(this))`, capture mouse on `(IInputElement)sender`, and set `e.Handled = true`.
     - Otherwise: keep existing immediate click behavior.
   - On `VideoPointer_MouseMove`: if `e.LeftButton == MouseButtonState.Pressed && CurrentViewMode == WindowViewMode.VideoFrame && !_isFullscreen` and `_pointerTracker.ShouldStartDrag(e.GetPosition(this))`, release mouse capture on `(IInputElement)sender`, reset `_pendingPointerTarget`, and call `DragMove()`.
   - On `VideoPointer_MouseLeftButtonUp`: release mouse capture if held; if `_pointerTracker.CompleteClick()`, execute the action for `_pendingPointerTarget` (`Surface` -> focus, `LeftSeek` -> `SeekRelativeSeconds(-1)`, `RightSeek` -> `SeekRelativeSeconds(+1)`) and reset `_pendingPointerTarget`.
   - On `VideoPointer_LostMouseCapture`: `_pointerTracker.Cancel(); _pendingPointerTarget = ...None;`

- [ ] **Step 3: Build solution and run all tests**

Run: `dotnet test VPVIP.slnx`
Expected: Build succeeds with 0 errors and all tests pass.

- [ ] **Step 4: Commit**

```bash
git add src/VPVIP/Views/FullscreenOverlayWindow.xaml src/VPVIP/Views/FullscreenOverlayWindow.xaml.cs src/VPVIP/MainWindow.xaml src/VPVIP/MainWindow.xaml.cs
git commit -m "feat: add Video Frame view with minimal border, floating bar switcher, and drag-to-move"
```
