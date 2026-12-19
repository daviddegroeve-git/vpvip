# VPVIP Windows Video Player Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build VPVIP, a minimalistic, mouse-first Windows WPF video player powered by `LibVLCSharp.WPF` with non-blocking async subtitle discovery (embedded → local folder → OpenSubtitles.com REST API) and manual subtitle loading.

**Architecture:** Clean separation between a pure .NET Core/Services layer (settings, folder navigation, filename parsing, OpenSubtitles 64-bit hashing, local subtitle scanning, async OpenSubtitles REST client, and cancellable subtitle coordinator—all unit-tested with xUnit) and a WPF UI layer (`MainWindow`, `FullscreenOverlayWindow`, `SubtitleSearchWindow`, `SettingsWindow`, `ShortcutsWindow`) hosting `LibVLCSharp.WPF.VideoView`.

**Tech Stack:** C# / .NET 11 (`net11.0-windows`, WPF), `LibVLCSharp`, `LibVLCSharp.WPF`, `VideoLAN.LibVLC.Windows`, `System.Text.Json`, `xUnit`.

**Spec:** [2026-12-19-vpvip-video-player-design.md](file:///c:/devdav/VPVIP/docs/superpowers/specs/2026-12-19-vpvip-video-player-design.md)

## Global Constraints

- **Platform:** Windows 10 / 11 desktop WPF application (`net11.0-windows`).
- **Codecs:** Bundled via `VideoLAN.LibVLC.Windows` NuGet package—no external codec packs required.
- **UI Thread Safety:** Zero blocking I/O or network calls on the WPF Dispatcher thread; all subtitle search/download/hashing runs on background `Task`s with `CancellationToken`.
- **Settings Path:** User settings persisted at `%AppData%\VPVIP\settings.json`.
- **Mouse-First Controls:** Dedicated `Prev File`, `-10s`, `Play/Pause`, `+10s`, `Next File` transport buttons, mouse-wheel volume, double-click fullscreen, drag-and-drop video/subtitle support, and end-of-video next/open prompt.

## Review Focus

1. **Small files (< 64 KB) in `OpenSubtitlesHasher`:** Must return a clear validation error / `ArgumentException` rather than crashing with `IOException` or `EndOfStreamException`.
2. **Messy real-world filenames in `MediaFilenameParser`:** Must cleanly parse dots, spaces, years, release tags, brackets, and `S01E02` / `1x02` patterns.
3. **Rapid video switching during in-flight subtitle search:** `SubtitleCoordinator` must cancel the previous `CancellationTokenSource` so stale subtitles never apply to the newly opened video.
4. **Missing/invalid OpenSubtitles API key, HTTP 401/429, or network timeout:** `OpenSubtitlesClient` must return structured non-throwing status results (`ApiKeyMissing`, `Unauthorized`, `RateLimited`, `TimedOut`, `Error`) without crashing or hanging.
5. **Corrupt `settings.json` or read-only video folder:** `SettingsService` must fall back to default `AppSettings` on corrupt JSON, and `SubtitleCoordinator` must fall back to `%TEMP%\VPVIP` when caching a downloaded `.srt` if the video's folder is not writable.

---

### Task 1: Solution Scaffolding, Git Init & Settings Persistence

**Files:**
- Create: `VPVIP.sln`
- Create: `src/VPVIP/VPVIP.csproj`
- Create: `tests/VPVIP.Tests/VPVIP.Tests.csproj`
- Create: `src/VPVIP/Models/AppSettings.cs`
- Create: `src/VPVIP/Services/SettingsService.cs`
- Test: `tests/VPVIP.Tests/Services/SettingsServiceTests.cs`

**Interfaces:**
- Produces:
  - `VPVIP.Models.AppSettings` (`PreferredSubtitleLanguage`, `OpenSubtitlesApiKey`, `AutoFetchSubtitles`, `SeekStepSeconds`, `Volume`, `IsMuted`, `RecentFiles`)
  - `VPVIP.Services.SettingsService(string? settingsFilePath = null)` with `Task<AppSettings> LoadAsync(CancellationToken ct = default)` and `Task SaveAsync(AppSettings settings, CancellationToken ct = default)`

- [ ] **Step 1: Initialize git repo and scaffold `.sln`, `VPVIP.csproj` (WPF + `LibVLCSharp.WPF` + `VideoLAN.LibVLC.Windows`), and `VPVIP.Tests.csproj` (xUnit)**

Run:
```powershell
git init
dotnet new sln -n VPVIP
dotnet new wpf -n VPVIP -o src/VPVIP -f net11.0-windows
dotnet new xunit -n VPVIP.Tests -o tests/VPVIP.Tests -f net11.0-windows
dotnet sln add src/VPVIP/VPVIP.csproj tests/VPVIP.Tests/VPVIP.Tests.csproj
dotnet add tests/VPVIP.Tests/VPVIP.Tests.csproj reference src/VPVIP/VPVIP.csproj
dotnet add src/VPVIP/VPVIP.csproj package LibVLCSharp.WPF
dotnet add src/VPVIP/VPVIP.csproj package VideoLAN.LibVLC.Windows
```

- [ ] **Step 2: Write failing tests for `SettingsService` (default creation, round-trip save/load, corrupt JSON fallback)**

```csharp
[Fact]
public async Task LoadAsync_ReturnsDefaults_WhenFileDoesNotExist()
{
    var path = Path.Combine(Path.GetTempPath(), $"vpvip_test_{Guid.NewGuid()}.json");
    var svc = new SettingsService(path);
    var settings = await svc.LoadAsync();
    Assert.Equal("en", settings.PreferredSubtitleLanguage);
    Assert.True(settings.AutoFetchSubtitles);
    Assert.Equal(10, settings.SeekStepSeconds);
    Assert.Equal(80, settings.Volume);
}

[Fact]
public async Task LoadAsync_ReturnsDefaults_WhenJsonIsCorrupt()
{
    var path = Path.Combine(Path.GetTempPath(), $"vpvip_corrupt_{Guid.NewGuid()}.json");
    await File.WriteAllTextAsync(path, "{ not valid json");
    var svc = new SettingsService(path);
    var settings = await svc.LoadAsync();
    Assert.Equal("en", settings.PreferredSubtitleLanguage);
    File.Delete(path);
}
```

- [ ] **Step 3: Run test to verify it fails**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj`
Expected: FAIL with missing `AppSettings` / `SettingsService`.

- [ ] **Step 4: Implement `AppSettings` and `SettingsService`**

Create `src/VPVIP/Models/AppSettings.cs` and `src/VPVIP/Services/SettingsService.cs` using `System.Text.Json` with `%AppData%\VPVIP\settings.json` as default path and try/catch fallback to `new AppSettings()` on corrupt JSON.

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj`
Expected: PASS

- [ ] **Step 6: Commit**

Run: `git add . ; git commit -m "chore: scaffold WPF solution and implement SettingsService"`

---

### Task 2: Folder Navigation & Local Subtitle Discovery

**Files:**
- Create: `src/VPVIP/Services/FolderNavigationService.cs`
- Create: `src/VPVIP/Services/LocalSubtitleFinder.cs`
- Test: `tests/VPVIP.Tests/Services/FolderNavigationServiceTests.cs`
- Test: `tests/VPVIP.Tests/Services/LocalSubtitleFinderTests.cs`

**Interfaces:**
- Produces:
  - `FolderNavigationService.GetAdjacentVideoFile(string currentFilePath, int offset) -> string?`
  - `LocalSubtitleFinder.FindBestSubtitle(string videoFilePath, string preferredLanguage = "en") -> string?`

- [ ] **Step 1: Write failing tests for `FolderNavigationService` and `LocalSubtitleFinder`**

Test `GetAdjacentVideoFile` with `+1` (next), `-1` (prev), boundary at start/end returning `null`, and ignoring non-video files (`.txt`, `.srt`, `.jpg`).
Test `LocalSubtitleFinder.FindBestSubtitle`:
- Exact stem match (`Movie.srt` for `Movie.mkv`)
- Language-tagged stem match (`Movie.en.srt` preferred over `Movie.es.srt` when `preferredLanguage = "en"`)
- Single subtitle in folder fallback when stem doesn't match
- Returns `null` when no subtitles exist.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj`
Expected: FAIL

- [ ] **Step 3: Implement `FolderNavigationService` and `LocalSubtitleFinder`**

Support video extensions `.mkv`, `.mp4`, `.avi`, `.mov`, `.wmv`, `.webm`, `.flv`, `.m4v`, `.ts`, `.mpg`, `.mpeg`.
Support subtitle extensions `.srt`, `.ass`, `.ssa`, `.vtt`, `.sub`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj`
Expected: PASS

- [ ] **Step 5: Commit**

Run: `git add . ; git commit -m "feat: add folder video navigation and local subtitle finder"`

---

### Task 3: Media Filename Parser & OpenSubtitles 64-bit Hasher

**Files:**
- Create: `src/VPVIP/Models/ParsedMediaInfo.cs`
- Create: `src/VPVIP/Services/MediaFilenameParser.cs`
- Create: `src/VPVIP/Services/OpenSubtitlesHasher.cs`
- Test: `tests/VPVIP.Tests/Services/MediaFilenameParserTests.cs`
- Test: `tests/VPVIP.Tests/Services/OpenSubtitlesHasherTests.cs`

**Interfaces:**
- Produces:
  - `ParsedMediaInfo(string Title, int? Year, int? Season, int? Episode, bool IsEpisode)`
  - `MediaFilenameParser.Parse(string filePathOrName) -> ParsedMediaInfo`
  - `OpenSubtitlesHasher.ComputeHashAsync(string filePath, CancellationToken ct = default) -> Task<(string HashHex, long FileSize)>`
  - `OpenSubtitlesHasher.ComputeHash(Stream stream) -> string`

- [ ] **Step 1: Write failing tests for `MediaFilenameParser` and `OpenSubtitlesHasher`**

Test `MediaFilenameParser.Parse` on:
- `"The.Matrix.1999.1080p.BluRay.x264-[YTS.MX].mkv"` → `Title="The Matrix"`, `Year=1999`, `IsEpisode=false`
- `"Breaking.Bad.S02E05.720p.WEB-DL.mkv"` → `Title="Breaking Bad"`, `Season=2`, `Episode=5`, `IsEpisode=true`
- `"Attack on Titan - 1x12.mp4"` → `Title="Attack on Titan"`, `Season=1`, `Episode=12`, `IsEpisode=true`
- `"My Video (2024).mp4"` → `Title="My Video"`, `Year=2024`, `IsEpisode=false`

Test `OpenSubtitlesHasher`:
- Throws `ArgumentException` when stream length < 65536 bytes (64 KB).
- Computes deterministic 16-char lowercase hex hash for a 128 KB+ buffer matching the official OpenSubtitles 64-bit little-endian sum algorithm (`size + sum(first 64KB as uint64) + sum(last 64KB as uint64)`).

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj`
Expected: FAIL

- [ ] **Step 3: Implement `ParsedMediaInfo`, `MediaFilenameParser`, and `OpenSubtitlesHasher`**

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj`
Expected: PASS

- [ ] **Step 5: Commit**

Run: `git add . ; git commit -m "feat: add media filename parser and OpenSubtitles 64-bit hasher"`

---

### Task 4: Async OpenSubtitles REST Client & Subtitle Coordinator

**Files:**
- Create: `src/VPVIP/Models/SubtitleSearchResult.cs`
- Create: `src/VPVIP/Services/OpenSubtitlesClient.cs`
- Create: `src/VPVIP/Services/SubtitleCoordinator.cs`
- Test: `tests/VPVIP.Tests/Services/OpenSubtitlesClientTests.cs`
- Test: `tests/VPVIP.Tests/Services/SubtitleCoordinatorTests.cs`

**Interfaces:**
- Consumes: `MediaFilenameParser`, `OpenSubtitlesHasher`, `LocalSubtitleFinder`, `AppSettings`
- Produces:
  - `SubtitleCandidate(int FileId, string FileName, string Language, double DownloadCount, bool IsHashMatch)`
  - `SubtitleSearchOutcome(SubtitleSearchStatus Status, IReadOnlyList<SubtitleCandidate> Results, string? ErrorMessage)` where `SubtitleSearchStatus` = `Success`, `NoResults`, `ApiKeyMissing`, `Unauthorized`, `RateLimited`, `TimedOut`, `Cancelled`, `Error`
  - `OpenSubtitlesClient(HttpClient httpClient)` with `SearchAsync(ParsedMediaInfo, string? hashHex, string language, string? apiKey, CancellationToken ct)` and `DownloadSubtitleAsync(int fileId, string? apiKey, CancellationToken ct) -> Task<string?>`
  - `SubtitleCoordinator` with `ResolveSubtitleAsync(string videoPath, AppSettings settings, IProgress<string>? statusProgress, CancellationToken ct) -> Task<SubtitleResolutionResult>`

- [ ] **Step 1: Write failing tests for `OpenSubtitlesClient` and `SubtitleCoordinator`**

Use a fake `HttpMessageHandler` to test:
- Missing API key returns `SubtitleSearchStatus.ApiKeyMissing` without making HTTP calls.
- HTTP 401 returns `Unauthorized`; HTTP 429 returns `RateLimited`; `TaskCanceledException` from timeout returns `TimedOut`.
- Valid JSON response parses `SubtitleCandidate` list.
- `SubtitleCoordinator`:
  - Returns local subtitle immediately without calling HTTP client when local `.srt` exists.
  - Falls back to online search when no local subtitle exists, downloads `.srt`, and saves `<VideoStem>.<lang>.srt` next to the video (or falls back to `%TEMP%\VPVIP` if directory is read-only / unauthorized).
  - Respects `CancellationToken` when cancelled mid-search.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj`
Expected: FAIL

- [ ] **Step 3: Implement `SubtitleSearchResult`, `OpenSubtitlesClient`, and `SubtitleCoordinator`**

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj`
Expected: PASS

- [ ] **Step 5: Commit**

Run: `git add . ; git commit -m "feat: add async OpenSubtitles REST client and SubtitleCoordinator"`

---

### Task 5: Main Window, Menu Bar, LibVLC Playback & Mouse-First Controls

**Files:**
- Modify: `src/VPVIP/App.xaml`
- Modify: `src/VPVIP/App.xaml.cs`
- Modify: `src/VPVIP/MainWindow.xaml`
- Modify: `src/VPVIP/MainWindow.xaml.cs`
- Create: `src/VPVIP/Views/FullscreenOverlayWindow.xaml`
- Create: `src/VPVIP/Views/FullscreenOverlayWindow.xaml.cs`

**Interfaces:**
- Consumes: `SettingsService`, `FolderNavigationService`
- Produces: Working WPF video player window with:
  - Dark minimalistic theme
  - Menus: `File` (`Open File`, `Open Folder`, `Recent Files`, `Open Next in Folder`, `Exit`), `Edit` (`Preferences...`, `Copy Timestamp`), `View` (`Fullscreen`, `Always on Top`, `Minimal Mode`, `Aspect Ratio`), `Playback` (`Play/Pause`, `Stop`, `Rewind 10s`, `Forward 10s`, `Speed`, `Previous File`, `Next File`), `Audio` (`Audio Track`, `Mute`, `Volume Up/Down`), `Subtitles` (`Load Subtitle File...`, `Search & Download Subtitles...`, `Auto-Fetch Subtitles`, `Subtitle Track`, `Subtitle Delay -500ms/+500ms/Reset`), `Help` (`Shortcuts & Mouse Controls`, `About`).
  - `VideoView` + bottom control bar (`Prev`, `-10s`, `Play/Pause`, `+10s`, `Next`, Seek slider with `HH:MM:SS`, `Subtitles` status button, `Mute`, `Volume` slider, `Fullscreen`).
  - Mouse-wheel volume (`±5%`), double-click fullscreen, drag-and-drop video or `.srt/.ass/.ssa/.vtt/.sub` files, end-of-playback one-click `Play Next File` / `Open File` prompt, and `FullscreenOverlayWindow` auto-hiding controls.

- [ ] **Step 1: Update `App.xaml` / `App.xaml.cs` with dark theme styles and CLI file-argument startup**
- [ ] **Step 2: Build `MainWindow.xaml` and `FullscreenOverlayWindow.xaml` with all menus, transport controls, and mouse-first interactions**
- [ ] **Step 3: Implement `MainWindow.xaml.cs` and `FullscreenOverlayWindow.xaml.cs` integrating `LibVLC` + `MediaPlayer` playback, dynamic Audio/Subtitle track menus, seek/volume/speed/delay, drag-and-drop, and end-of-playback prompt**
- [ ] **Step 4: Build and verify compilation**

Run: `dotnet build VPVIP.sln`
Expected: Build succeeded with 0 errors.

- [ ] **Step 5: Commit**

Run: `git add . ; git commit -m "feat: implement WPF MainWindow, LibVLC playback, menus, and mouse-first controls"`

---

### Task 6: Subtitle Picker, Settings & Shortcuts Dialogs + Full Subtitle Wiring

**Files:**
- Create: `src/VPVIP/Views/SubtitleSearchWindow.xaml`
- Create: `src/VPVIP/Views/SubtitleSearchWindow.xaml.cs`
- Create: `src/VPVIP/Views/SettingsWindow.xaml`
- Create: `src/VPVIP/Views/SettingsWindow.xaml.cs`
- Create: `src/VPVIP/Views/ShortcutsWindow.xaml`
- Create: `src/VPVIP/Views/ShortcutsWindow.xaml.cs`
- Modify: `src/VPVIP/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `SubtitleCoordinator`, `OpenSubtitlesClient`, `SettingsService`, `AppSettings`

- [ ] **Step 1: Implement `SettingsWindow` (preferred language, OpenSubtitles API key, auto-fetch toggle, seek step seconds)**
- [ ] **Step 2: Implement `SubtitleSearchWindow` (non-blocking async search with query/season/episode override, results list, one-click Download & Apply)**
- [ ] **Step 3: Implement `ShortcutsWindow` (keyboard & mouse controls reference)**
- [ ] **Step 4: Wire `SubtitleCoordinator` into `MainWindow.xaml.cs` on media load (embedded track check → local scan → async OpenSubtitles auto-fetch with cancellation on video switch) and wire `Edit -> Preferences`, `Subtitles -> Search & Download Subtitles...`, `Help -> Shortcuts`**
- [ ] **Step 5: Run full test suite and build**

Run: `dotnet test VPVIP.sln ; dotnet build VPVIP.sln`
Expected: All tests PASS, build succeeded with 0 errors.

- [ ] **Step 6: Commit**

Run: `git add . ; git commit -m "feat: wire non-blocking subtitle coordinator, search picker, settings, and shortcuts"`
