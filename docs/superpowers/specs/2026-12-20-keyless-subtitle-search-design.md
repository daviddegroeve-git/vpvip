# Keyless Subtitle Search Design

## Intent
Allow VPVIP users to search, download, and auto-fetch subtitles without needing an OpenSubtitles API key, while preserving the OpenSubtitles REST API as the preferred option when an API key is configured.

## Goals & Non-Goals
- **Goals:**
  - Add a keyless subtitle provider (`PodnapisiClient`) using Podnapisi's public XML search (`sXML=1`) and download endpoint.
  - Add a configurable subtitle source option (`Auto`, `OpenSubtitles API`, `Podnapisi (No Key)`) in `AppSettings`, `SettingsWindow`, and `SubtitleSearchWindow`.
  - Support both automatic background subtitle resolution (`SubtitleCoordinator`) and interactive search/download (`SubtitleSearchWindow`).
- **Non-Goals:**
  - Bundling or hardcoding a shared OpenSubtitles API key.
  - Multi-provider HTML scraping or browser-redirect workflows.

## Approaches Considered
1. **Keyless provider fallback (`PodnapisiClient`) — Chosen:** Queries Podnapisi's `sXML=1` endpoint directly over HTTP, parses `<subtitle>` results, and downloads/extracts `.srt`/`.ass`/`.ssa`/`.vtt`/`.sub` from the returned ZIP or text stream. Zero setup, works in-app, trades off `moviehash` accuracy and depends on Podnapisi's public endpoint remaining available.
2. **Browser-assisted search — Rejected:** Opens an external browser for manual download; reliable against HTML changes, but breaks the in-app experience.

## Design
### 1. Models & Settings
- Add `SubtitleProviderOption` (or string setting `SubtitleProvider` in `AppSettings`, defaulting to `"auto"`):
  - `"auto"`: Use OpenSubtitles API when `OpenSubtitlesApiKey` is set; otherwise use Podnapisi (no key).
  - `"opensubtitles"`: Always use OpenSubtitles API.
  - `"podnapisi"`: Always use Podnapisi (no key).
- Extend `SubtitleCandidate` with `SubtitleProvider` (`OpenSubtitles` or `Podnapisi`) and `string? ExternalId` (the Podnapisi `pid`), keeping `FileId` for OpenSubtitles.

### 2. `PodnapisiClient`
- `SearchAsync(ParsedMediaInfo media, string language, CancellationToken ct)`:
  - Builds `GET https://www.podnapisi.net/subtitles/search/old?sXML=1` with `sK` (`media.Title`), `sL` (`language`), `sY` (`media.Year`), `sTS` (`media.Season`), `sTE` (`media.Episode`).
  - Parses `<subtitle>` XML elements (`<pid>`, `<release>` / `<title>`, `<language>`, `<downloads>`).
  - Maps HTTP/timeout/cancellation errors to `SubtitleSearchOutcome` (`RateLimited`, `TimedOut`, `Cancelled`, `Error`, `NoResults`, `Success`).
- `DownloadSubtitleAsync(string pid, CancellationToken ct)`:
  - Requests `GET https://www.podnapisi.net/subtitles/{pid}/download`.
  - If the payload starts with ZIP magic bytes (`PK`), opens it with `System.IO.Compression.ZipArchive` and extracts the first subtitle file (`.srt`, `.ass`, `.ssa`, `.vtt`, `.sub`); otherwise reads it as UTF-8 text.

### 3. Routing & UI
- `SubtitleCoordinator.ResolveSubtitleAsync`: selects `OpenSubtitlesClient` or `PodnapisiClient` based on `settings.SubtitleProvider` and whether `OpenSubtitlesApiKey` is present, then downloads via the matching client.
- `SettingsWindow`: adds a **Subtitle Source** dropdown (`Auto (OpenSubtitles API if key set, else Podnapisi)`, `OpenSubtitles API (Key required)`, `Podnapisi (No API Key)`).
- `SubtitleSearchWindow`: adds a compact **Source** dropdown next to **Lang** initialized from `settings.SubtitleProvider`, allowing on-the-fly switching between `Auto`, `OpenSubtitles`, and `Podnapisi`.

## Testing
- Unit tests for `PodnapisiClient` (XML parsing, empty/malformed XML, ZIP extraction, plain-text fallback, rate-limit/timeout handling) using stubbed `HttpMessageHandler`.
- Unit tests for `SubtitleCoordinator` provider selection (`auto` without key -> Podnapisi, `auto` with key -> OpenSubtitles, explicit `podnapisi` -> Podnapisi even when key is set).
