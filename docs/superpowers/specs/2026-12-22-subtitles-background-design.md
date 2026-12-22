# Subtitles Background Design

**Date:** 2026-12-22
**Status:** Approved

## Intent & Why
Make soft subtitles readable when they overlap hardcoded (burned-in) subtitles by placing a dark semi-transparent background behind the subtitle text.

## Approaches Considered
1. **LibVLC Freetype background flags (Chosen):** Pass `--freetype-background-opacity=190` and `--freetype-background-color=0` to `LibVLC`. Works for all text subtitle tracks with minimal code and high contrast.
2. **Custom WPF subtitle layer (Not chosen):** Instant live toggle and full-width band, but requires building/maintaining a `.srt`/`.vtt` parser and falls back for embedded/bitmap tracks.

## Goals & Non-Goals
- **Goals:**
  - Add a persistent `SubtitlesBackground` (`bool`, default `false`) setting in `AppSettings`.
  - Expose a checkable **Subtitles Background** item in the **Subtitles** menu and the video context menu.
  - Apply the setting on startup and when toggled mid-playback (reinitializing `LibVLC`/`MediaPlayer` and resuming at the current timestamp, play/pause state, and subtitle track).
- **Non-Goals:**
  - Real-time pixel blur or custom WPF subtitle rendering.

## Changes
- `src/VPVIP/Models/AppSettings.cs`: Add `SubtitlesBackground` property.
- `src/VPVIP/MainWindow.xaml`: Add checkable `Subtitles Background` menu items in the main `Subtitles` menu and context menu.
- `src/VPVIP/MainWindow.xaml.cs`: Load `_settings` before initializing `LibVLC`, extract a `LibVLC`/`MediaPlayer` initialization helper that includes the freetype flags when enabled, and handle live toggling by recreating `LibVLC`/`MediaPlayer` and restoring playback state.
