# Video Frame View Design

**Date:** 2026-12-20
**Size:** Small change

## Intent & Why

Add a **Video Frame** view to VPVIP that shows only the video inside a minimal, resizable window frame—hiding both the top menu/title bar and the bottom playback bar—while keeping full playback control through the auto-hiding floating overlay bar and allowing the window to be moved by dragging anywhere on the video.

## Goals, Non-Goals, Anti-Goals

- **Goals:**
  - Add a **Video Frame** view alongside **Normal** and **Minimal Mode** (`Ctrl+M`), unified under a single `WindowViewMode` (`Normal`, `Minimal`, `VideoFrame`).
  - Show only the video inside a minimal 1px border frame (with existing `WindowChrome` 6px resize edges); hide that frame completely when entering **Fullscreen** (`F11`).
  - Reuse the existing auto-hiding `FullscreenOverlayWindow` floating bar in **Video Frame** mode for playback controls, seek, volume, and status.
  - Add a **View** switcher button to `FullscreenOverlayWindow` so the user can easily switch between **Normal**, **Minimal**, and **Video Frame** (and exit Fullscreen if needed).
  - Support left-click-and-drag anywhere on the video surface (including the top 32px and left/right seek zones) to move the window, while preserving:
    - Single-click on `LeftSeekZone` / `RightSeekZone` to seek -10s / +10s (per `SeekStepSeconds`).
    - Double-click anywhere on the video to toggle Fullscreen.
- **Non-Goals:**
  - Persisting the active view mode across app restarts (can be added later if desired; my call: start in `Normal` on launch, matching current `MinimalMode` behavior).
  - Changing the layout or behavior of **Normal** or **Minimal Mode** beyond unifying their state.
- **Anti-Goals:**
  - Losing click-to-seek or double-click-to-fullscreen when enabling drag-to-move.
  - Leaving the minimal frame visible in Fullscreen.

## Constraints

- WPF `WindowChrome` with `CaptionHeight="32"` intercepts mouse events in the top 32px; in `VideoFrame` mode `CaptionHeight` must be `0` so the top 32px of the video behaves identically to the rest of the video surface while `ResizeBorderThickness="6"` continues to allow edge resizing.
- `FullscreenOverlayWindow` is currently positioned and shown/hidden only when `_isFullscreen` is true; it must also track `MainWindow` position/size (`LocationChanged`, `SizeChanged`) when in `VideoFrame` mode.
- `LeftSeekZone` and `RightSeekZone` sit above `VideoOverlay` in Z-order and currently set `e.Handled = true` on `MouseLeftButtonDown`; drag-to-move must work seamlessly across `VideoOverlay`, `LeftSeekZone`, and `RightSeekZone`.

## Approaches Considered

1. **Unified View Mode (`Normal` / `Minimal` / `VideoFrame`) — Picked**
   - Replaces the standalone `MinimalModeMenuItem` boolean with a single `WindowViewMode` enum (`Normal`, `Minimal`, `VideoFrame`), keeping `_isFullscreen` as an orthogonal overlay state so exiting Fullscreen returns to the active view mode.
   - *Tradeoff:* Requires updating existing `MinimalModeMenuItem.IsChecked` references in `MainWindow.xaml.cs`, but eliminates conflicting mode combinations and keeps the View menu, context menu, and floating bar switcher in sync.
2. **Separate `VideoFrame` Boolean Toggle**
   - Adds a second boolean flag on top of `MinimalModeMenuItem`.
   - *Tradeoff:* Smaller initial diff, but introduces ambiguous overlapping state (e.g., Minimal + VideoFrame both checked) and makes a single View switcher on the floating bar awkward.

## Design Decisions

- **Unified View State (`MainWindow`):**
  - Introduce `enum WindowViewMode { Normal, Minimal, VideoFrame }` and `ApplyViewMode(WindowViewMode mode)` (my call).
  - **View Menu & Context Menu:** Keep `Minimal Mode (Hide Menu)` (`Ctrl+M`) and add `Video Frame` (`Ctrl+Shift+M`, registered in `ShortcutService`), both acting as mutually exclusive mode toggles (clicking an active mode returns to `Normal`, or selecting another switches directly).
  - **Minimal Frame:** Wrap `RootGrid` (or style `MainWindow` root border) with a 1px `BorderBrush="{StaticResource BorderSubtle}"` when in `VideoFrame` mode (and `0` thickness in `Normal`, `Minimal`, and `Fullscreen`).
  - **Fullscreen Interaction:** Entering Fullscreen hides the frame (`BorderThickness = 0`), sets `WindowChrome` to `null`, and shows `FullscreenOverlayWindow`. Exiting Fullscreen restores the previous `WindowViewMode` (so returning to `VideoFrame` restores the 1px frame, `CaptionHeight="0"`, and floating overlay bar).
- **Floating Bar (`FullscreenOverlayWindow`) & View Switcher:**
  - Show and auto-hide `FullscreenOverlayWindow` in both `VideoFrame` and `Fullscreen` modes (repositioning on `LocationChanged` / `SizeChanged` in `VideoFrame`).
  - Add a **View** button (e.g., `🗔 View` or `View ▾`) on the right side of `FullscreenOverlayWindow` next to the Fullscreen/Exit button. Clicking it opens a compact `ContextMenu` with **Normal**, **Minimal Mode**, and **Video Frame** (marking the current mode), so the user can switch views in one click without needing the top menu bar (my call: popup menu on click so any view is 1 click away, rather than cycling).
  - Update the `FullscreenOverlayWindow` right-most button label/tooltip dynamically: `⛶ Fullscreen` when in `VideoFrame`, and `⛶ Exit` when in `Fullscreen` (my call).
- **Click vs. Drag-to-Move on Video Surface:**
  - Attach a shared pointer-tracking helper to `VideoOverlay`, `LeftSeekZone`, and `RightSeekZone`:
    - On `MouseLeftButtonDown`: if `e.ClickCount == 2`, toggle Fullscreen immediately. Otherwise, record the press point (only in `VideoFrame` mode; in `Normal`/`Minimal`, keep existing immediate behavior).
    - On `MouseMove` with left button pressed in `VideoFrame` mode: once movement exceeds `SystemParameters.MinimumHorizontalDragDistance` / `MinimumVerticalDragDistance`, call `DragMove()` (and mark dragged so release does not seek).
    - On `MouseLeftButtonUp`: if no drag occurred, focus the video surface (for `VideoOverlay`) or perform the relative seek (`LeftSeekZone` / `RightSeekZone`, using `_settings.SeekStepSeconds` — note: existing code had `-1`/`+1` in `LeftSeekZone_MouseLeftButtonDown` / `RightSeekZone_MouseLeftButtonDown` or `SeekStepSeconds`; builder should preserve existing seek call).

## Left to the Builder

- Wire `ShortcutIds.VideoFrame` (`Ctrl+Shift+M`) in `ShortcutService.cs` and `MainWindow.xaml.cs`.
- Update `PositionOverlay()` and `Window_LocationChanged` / `Window_SizeChanged` in `MainWindow.xaml.cs` so `FullscreenOverlayWindow` tracks the window cleanly in `VideoFrame` mode (and respects `WindowState == WindowState.Maximized` if maximized in `VideoFrame`).
- Ensure `TopHoverStrip` (for Minimal Mode menu reveal) only activates in `Minimal` mode, not `VideoFrame` mode.
- Add unit tests if applicable and verify `dotnet build` / `dotnet test` pass.
