# Remaining Time Toggle Design

## Intent & Why
Let users click the time readout to toggle between **elapsed time** (`00:06:41`) and **remaining time** (`-01:14:19`), giving the same quick check YouTube provides while keeping VPVIP's existing seek bar layout intact.

## Size
Small change.

## Goals
- Clicking the left time readout in `MainWindow` or `FullscreenOverlayWindow` toggles between elapsed and remaining time.
- Keep `MainWindow` and `FullscreenOverlayWindow` synchronized on the same toggle state.
- Persist the preference (`ShowRemainingTime` in `AppSettings`) across sessions.
- Provide clear clickable affordance (`Cursor="Hand"`, tooltip indicating click-to-toggle).
- Format remaining time as `-{FormatTime(remainingMs)}` (clamped so `remainingMs >= 0`).

## Non-Goals / Anti-Goals
- Do not merge the elapsed and total labels into a single `time / total` pill.
- Do not alter `FormatTime` for resume prompts, status messages, or clipboard copy.

## Constraints
- When media is not loaded or `lengthMs <= 0`, fall back to `FormatTime(timeMs)` (or `00:00:00` when stopped) instead of showing negative or invalid remaining time.
- Clicking the time readout must not accidentally trigger seek or window drag gestures.

## Approaches Considered
1. **Keep the left/right split (Picked)** — Keep the elapsed/remaining label on the left of the seek slider and total duration on the right; clicking the left label toggles between elapsed and remaining. Preserves the symmetric seek bar and full slider width.
2. **Combined YouTube-style `time / total` pill (Rejected)** — Merge both into a single clickable readout. Rejected because it changes the seek bar layout.

## Left to the Builder
- Choice of clickable element styling (transparent `Button` or `TextBlock` with `Cursor="Hand"` and `MouseLeftButtonUp`) matching existing theme resources (`TextMuted`).
- Extracting a pure formatting helper so remaining-time calculation and edge cases can be unit tested.
