# VPVIP — Windows Minimalistic Video Player Design

**Date:** 2026-12-19  
**Target Platform:** Windows 10 / 11  
**Stack:** C# / WPF (.NET) + `LibVLCSharp.WPF` + `VideoLAN.LibVLC.Windows`

---

## 1. Intent & Why

Build a personal daily-driver Windows video player (**VPVIP**) that keeps VLC's smoothness and universal "plays anything" codec reliability while fixing VLC's biggest daily pain points:
1. **No UI freezes on subtitle lookup:** VLC's VLSub plugin frequently blocks and puts the player into "Not Responding." All subtitle searching and downloading in VPVIP must be asynchronous, non-blocking, and cancellable.
2. **Mouse-first / couch-friendly ergonomics:** When away from the keyboard, common actions—especially rewinding/forwarding 10 seconds, adjusting volume, and opening the next/another file when playback finishes—must be effortless with just the mouse.

---

## 2. Goals, Non-Goals, and Anti-Goals

### Goals
- **Minimalistic desktop UI:** Clean dark-mode interface with classic Windows menus (`File`, `Edit`, `View`, `Playback`, `Audio`, `Subtitles`, `Help`) and an uncluttered control bar.
- **Out-of-the-box codec support:** Play all common video/audio containers and codecs (MKV, MP4, AVI, WebM, MOV, H.264, HEVC/H.265, AV1, VP9, AAC, AC3, DTS, etc.) without installing external codec packs.
- **Smart, non-blocking subtitles:** Automatically check embedded tracks → local folder files → online subtitle APIs (movies and TV shows), plus manual subtitle loading via file picker or drag-and-drop.
- **Mouse-first controls:** Prominent `-10s` / `+10s` buttons, mouse-wheel volume, easy `Prev`/`Next` file in folder, and quick access to recent/next files.

### Non-Goals (v1)
- Cross-platform support (macOS/Linux).
- Media library management, transcoding, or streaming/Chromecast/DLNA.
- Custom skinning engines or complex multi-window dockable panels.

### Anti-Goals
- Blocking the WPF UI thread for network requests, file hashing, or folder scanning.
- Requiring the user to install K-Lite or external VLC/mpv binaries separately.
- Cluttered, multi-row toolbars or intrusive popups during playback.

---

## 3. Constraints

- **Platform & Runtime:** Windows 10/11 using the installed .NET SDK (WPF desktop app).
- **Codec Bundling:** `VideoLAN.LibVLC.Windows` NuGet package bundles `libvlc` and FFmpeg codecs directly with the app.
- **Subtitle API:** OpenSubtitles.com REST API v1 requires a free user `Api-Key` (stored locally in user settings). The player must handle missing/invalid API keys gracefully with a non-blocking status/prompt rather than errors or hangs.

---

## 4. Approaches Considered

1. **C# / WPF (.NET) + `LibVLCSharp.WPF` + `VideoLAN.LibVLC.Windows` *(Selected)***
   - *Pros:* Uses VLC's exact codec engine (`libvlc`) with hardware acceleration and smoothness; native Windows menu bar; clean `async/await` + `CancellationToken` networking; `.NET` SDK is already installed.
   - *Trade-off:* Windows-only; `VideoView` uses an `HwndHost`, so fullscreen floating controls use a lightweight transparent WPF overlay window (standard pattern for `LibVLCSharp.WPF`).
2. **Python (PySide6) + `python-vlc` or `libmpv`**
   - *Trade-off:* Does not bundle native codecs via pip alone (requires external VLC/mpv installation), heavier distribution, slower startup.
3. **Electron / Web UI**
   - *Trade-off:* HTML5 `<video>` lacks MKV, HEVC, and AC3/DTS support out of the box.

---

## 5. Architecture & UX Design

### 5.1 Menu Bar & Commands
- **`File`**: Open File (`Ctrl+O`), Open Folder, Recent Files (submenu), Open Next in Folder, Exit (`Alt+F4`).
- **`Edit`**: Preferences / Settings (preferred subtitle language, OpenSubtitles API key, auto-fetch toggle, seek step seconds), Copy Current Timestamp.
- **`View`**: Fullscreen (`F11` / double-click), Always on Top, Minimal Mode (hide menu bar, `Ctrl+M`), Aspect Ratio (Default, 16:9, 4:3, Fill).
- **`Playback`**: Play/Pause (`Space`), Stop, Rewind 10s (`Left`), Forward 10s (`Right`), Playback Speed (`0.5x`, `1.0x`, `1.25x`, `1.5x`, `2.0x`), Previous File in Folder, Next File in Folder.
- **`Audio`**: Audio Track (dynamic submenu), Mute (`M`), Volume Up / Volume Down.
- **`Subtitles`**: Load Subtitle File... (`.srt`, `.ass`, `.ssa`, `.vtt`, `.sub`), Search & Download Subtitles... (non-blocking picker), Auto-Fetch Subtitles (toggle), Subtitle Track (dynamic submenu + Disable), Subtitle Delay (`-500ms`, `+500ms`, Reset).
- **`Help`**: Shortcuts & Mouse Controls, About.

### 5.2 Video Surface & Mouse-First Controls
- **Main Window:** Dark-themed window with top `Menu`, central `VideoView`, and a slim docked bottom control bar (auto-hides in Fullscreen via an overlay window that appears on mouse movement).
- **Bottom Control Bar:**
  - Seek slider with elapsed / total time (`HH:MM:SS`).
  - Left/Center transport: `Prev File`, `-10s`, `Play/Pause`, `+10s`, `Next File`.
  - Right controls: `Subtitles` quick button (shows status/opens picker), `Mute` button + `Volume` slider (`0–100%`), `Fullscreen` button.
- **Mouse Interactions:**
  - **Scroll wheel over video:** Adjust volume in 5% increments with a brief, non-blocking OSD text overlay.
  - **Double-click video:** Toggle Fullscreen.
  - **Drag & Drop:** Dropping a video file opens and plays it; dropping a subtitle file (`.srt`, `.ass`, `.ssa`, `.vtt`, `.sub`) loads it onto the current video.
  - **End of Playback:** When a video finishes, display a clean mouse-clickable prompt/bar action to **Play Next File in Folder** or **Open File** (plus `Prev`/`Next` always visible on the bar).

### 5.3 Non-Blocking Subtitle Pipeline
All subtitle discovery runs on background `Task`s with a `CancellationTokenSource` that cancels immediately if the user switches videos or closes the app:
1. **Embedded Tracks:** Inspect `libvlc` subtitle tracks after media parses; auto-select a track matching the user's preferred language if present.
2. **Local Folder Scan:** Scan the video's directory for `.srt`, `.ass`, `.ssa`, `.vtt`, `.sub` files matching the video filename stem (e.g., `Movie.2024.en.srt`), or a single subtitle file in the same folder. Load automatically if found.
3. **Online Subtitle API (Fallback):** If auto-fetch is enabled and neither (1) nor (2) yielded subtitles:
   - Compute OpenSubtitles 64-bit movie hash + file byte size, and parse title/year/season/episode from the filename (e.g., `Show.Name.S01E02...`).
   - Query OpenSubtitles.com REST API v1 asynchronously with a short timeout (12s) and show a non-intrusive status indicator (`Searching subtitles...` → `Subtitles loaded` / `No subtitles found` / `API key needed`).
   - Auto-download and load the best match (or let the user pick via `Subtitles -> Search & Download Subtitles...`), caching the downloaded `.srt` next to the video file (`<VideoStem>.<lang>.srt`) so future plays are instant.
4. **Manual Load:** `Subtitles -> Load Subtitle File...` or drag-and-drop attaches the subtitle immediately via `MediaPlayer.AddSlave(MediaSlaveType.Subtitle, ...)`.

### 5.4 Settings & Persistence
- Store user preferences in `%AppData%\VPVIP\settings.json`:
  - Preferred subtitle language(s) (default: `en`)
  - OpenSubtitles API key
  - Auto-fetch subtitles enabled (default: `true`)
  - Seek step seconds (default: `10`)
  - Last volume & mute state
  - Recent files list (up to 10)

---

## 6. Left to the Builder

- Exact NuGet package versions compatible with the installed .NET SDK (`LibVLCSharp`, `LibVLCSharp.WPF`, `VideoLAN.LibVLC.Windows`).
- Internal project structure (ViewModels / Services / Views), filename parsing regexes, OpenSubtitles hash implementation, and unit tests for filename parsing, OpenSubtitles hashing, and subtitle resolution order.
