# Keyless Subtitle Search Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a keyless Podnapisi subtitle provider and a configurable Subtitle Source option (`Auto`, `OpenSubtitles API`, `Podnapisi (No API Key)`) across auto-fetch, manual search, and Preferences.

**Architecture:** Introduce `PodnapisiClient` alongside `OpenSubtitlesClient`, tag `SubtitleCandidate` with its source provider (`SubtitleProviderKind`) and optional `ExternalId`, and route both `SubtitleCoordinator` and `SubtitleSearchWindow` through `AppSettings.SubtitleProvider` (`"auto"`, `"opensubtitles"`, `"podnapisi"`).

**Tech Stack:** C# / .NET 11 WPF, `System.Net.Http.HttpClient`, `System.Xml.Linq`, `System.IO.Compression.ZipArchive`, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-20-keyless-subtitle-search-design.md`

## Global Constraints
- Target framework: `net11.0-windows` (WPF + xUnit).
- Default `AppSettings.SubtitleProvider` is `"auto"` (OpenSubtitles API when `OpenSubtitlesApiKey` is non-empty, otherwise Podnapisi).
- Never bundle or hardcode an OpenSubtitles API key.
- All HTTP calls must respect `CancellationToken` and a bounded request timeout without blocking the UI thread.

## Review Focus
- Corrupt or empty `.zip` / non-subtitle files returned by Podnapisi download endpoint must return `null` cleanly rather than throwing `InvalidDataException`.
- Malformed or non-XML HTML error pages (e.g. rate-limit/Cloudflare HTML) returned by `sXML=1` must map to `SubtitleSearchStatus.Error` instead of throwing `XmlException`.
- Missing/whitespace `SubtitleProvider` in existing `settings.json` files must normalize to `"auto"` on load.
- Selecting `Podnapisi (No API Key)` in `SubtitleSearchWindow` or `SettingsWindow` must work even when `OpenSubtitlesApiKey` is empty, and must use Podnapisi even when `OpenSubtitlesApiKey` is set.
- `SubtitleSearchWindow` must download using the provider of the selected `SubtitleCandidate`, even if the user changes the Source dropdown after running a search.

---

### Task 1: Settings & Candidate Models

**Files:**
- Modify: `src/VPVIP/Models/AppSettings.cs`
- Modify: `src/VPVIP/Services/SettingsService.cs`
- Modify: `src/VPVIP/Models/SubtitleSearchResult.cs`
- Test: `tests/VPVIP.Tests/Services/SettingsServiceTests.cs`

**Interfaces:**
- Produces:
  - `AppSettings.SubtitleProvider` (`string`, default `"auto"`, valid values `"auto"`, `"opensubtitles"`, `"podnapisi"`)
  - `SubtitleProviderKind` enum (`OpenSubtitles`, `Podnapisi`)
  - `SubtitleCandidate(int FileId, string FileName, string Language, double DownloadCount, bool IsHashMatch, SubtitleProviderKind Provider = SubtitleProviderKind.OpenSubtitles, string? ExternalId = null)`

- [ ] **Step 1: Write failing test in `tests/VPVIP.Tests/Services/SettingsServiceTests.cs`**

Add `LoadAsync_NormalizesMissingSubtitleProvider_ToAuto` verifying that loading a `settings.json` without `SubtitleProvider` (or with `"INVALID"`) yields `"auto"`, and saving/loading `"podnapisi"` preserves `"podnapisi"`.

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test --filter SettingsServiceTests`
Expected: FAIL because `AppSettings.SubtitleProvider` does not exist yet.

- [ ] **Step 3: Update `AppSettings.cs`, `SettingsService.cs`, and `SubtitleSearchResult.cs`**

- Add `public string SubtitleProvider { get; set; } = "auto";` to `AppSettings`.
- Add `NormalizeSubtitleProvider(string? value)` in `SettingsService` (returns `"opensubtitles"` or `"podnapisi"` if matched case-insensitively, else `"auto"`) and apply in both `LoadAsync` and `SaveAsync`.
- Add `SubtitleProviderKind { OpenSubtitles, Podnapisi }` and extend `SubtitleCandidate` with optional `SubtitleProviderKind Provider = SubtitleProviderKind.OpenSubtitles, string? ExternalId = null` in `SubtitleSearchResult.cs`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test --filter SettingsServiceTests`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/VPVIP/Models/AppSettings.cs src/VPVIP/Services/SettingsService.cs src/VPVIP/Models/SubtitleSearchResult.cs tests/VPVIP.Tests/Services/SettingsServiceTests.cs
git commit -m "feat: add SubtitleProvider setting and candidate provider metadata"
```

---

### Task 2: `PodnapisiClient` (Keyless XML Search & ZIP/Text Download)

**Files:**
- Create: `src/VPVIP/Services/PodnapisiClient.cs`
- Create: `tests/VPVIP.Tests/Services/PodnapisiClientTests.cs`

**Interfaces:**
- Consumes: `ParsedMediaInfo`, `SubtitleCandidate`, `SubtitleSearchOutcome`, `SubtitleSearchStatus`, `SubtitleProviderKind`
- Produces:
  - `public sealed class PodnapisiClient(HttpClient? httpClient = null)`
  - `public Task<SubtitleSearchOutcome> SearchAsync(ParsedMediaInfo media, string language, CancellationToken ct = default)`
  - `public Task<string?> DownloadSubtitleAsync(string pid, CancellationToken ct = default)`

- [ ] **Step 1: Write failing tests in `tests/VPVIP.Tests/Services/PodnapisiClientTests.cs`**

Cover:
- `SearchAsync_ParsesXmlCandidates_OnValidResponse`: verifies `sXML=1`, `sK`, `sL`, `sY`, `sTS`, `sTE` query parameters and parsed `SubtitleCandidate` (`Provider = SubtitleProviderKind.Podnapisi`, `ExternalId = pid`, `FileName`, `Language`, `DownloadCount`).
- `SearchAsync_ReturnsNoResults_WhenXmlHasNoSubtitles`
- `SearchAsync_ReturnsError_OnMalformedXmlOrHtmlResponse` (Review Focus: HTML error page)
- `SearchAsync_ReturnsRateLimited_On429` and `SearchAsync_ReturnsTimedOut_OnTimeout`
- `DownloadSubtitleAsync_ExtractsSrtFromZipPayload`: builds an in-memory `ZipArchive` containing `movie.srt`, returns its text.
- `DownloadSubtitleAsync_ReturnsPlainText_WhenPayloadIsNotZip`
- `DownloadSubtitleAsync_ReturnsNull_OnCorruptZipPayload` (Review Focus: corrupt ZIP)

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter PodnapisiClientTests`
Expected: FAIL (`PodnapisiClient` not found).

- [ ] **Step 3: Implement `PodnapisiClient` in `src/VPVIP/Services/PodnapisiClient.cs`**

- Search `https://www.podnapisi.net/subtitles/search/old?sXML=1&...` with `User-Agent: VPVIP/1.0` and 12s timeout.
- Parse `<subtitle>` elements using `XDocument.Parse`, reading `<pid>`, `<release>` (fallback `<title>`), `<language>`, `<downloads>`.
- Download `https://www.podnapisi.net/subtitles/{Uri.EscapeDataString(pid)}/download`; inspect first 2 bytes for `PK` (`0x50, 0x4B`). If ZIP, open `ZipArchive` and read the first entry ending in `.srt`, `.ass`, `.ssa`, `.vtt`, or `.sub` (catching `InvalidDataException` -> `null`). Otherwise decode UTF-8 string.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test --filter PodnapisiClientTests`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/VPVIP/Services/PodnapisiClient.cs tests/VPVIP.Tests/Services/PodnapisiClientTests.cs
git commit -m "feat: add keyless PodnapisiClient for XML search and ZIP subtitle download"
```

---

### Task 3: `SubtitleCoordinator` Provider Routing

**Files:**
- Modify: `src/VPVIP/Services/SubtitleCoordinator.cs`
- Modify: `tests/VPVIP.Tests/Services/SubtitleCoordinatorTests.cs`

**Interfaces:**
- Consumes: `OpenSubtitlesClient`, `PodnapisiClient`, `AppSettings.SubtitleProvider`, `SubtitleCandidate.Provider`, `SubtitleCandidate.ExternalId`
- Produces:
  - `SubtitleCoordinator(LocalSubtitleFinder localFinder, OpenSubtitlesClient apiClient, PodnapisiClient? podnapisiClient = null)`
  - `public static SubtitleProviderKind ResolveProvider(AppSettings settings)`

- [ ] **Step 1: Write failing tests in `tests/VPVIP.Tests/Services/SubtitleCoordinatorTests.cs`**

Cover:
- `ResolveSubtitleAsync_UsesPodnapisi_WhenAutoAndApiKeyMissing` (Review Focus: works without API key)
- `ResolveSubtitleAsync_UsesOpenSubtitles_WhenAutoAndApiKeyPresent`
- `ResolveSubtitleAsync_UsesPodnapisi_WhenExplicitlySelectedEvenIfApiKeyPresent` (Review Focus: explicit override)
- `ResolveSubtitleAsync_ReturnsApiKeyMissing_WhenOpenSubtitlesExplicitlySelectedWithoutKey`

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter SubtitleCoordinatorTests`
Expected: FAIL

- [ ] **Step 3: Update `SubtitleCoordinator.cs`**

- Accept optional `PodnapisiClient? podnapisiClient = null` (default `new PodnapisiClient()`).
- Add `ResolveProvider(AppSettings settings)`: `"podnapisi"` -> `Podnapisi`, `"opensubtitles"` -> `OpenSubtitles`, `"auto"` -> `OpenSubtitles` if `!string.IsNullOrWhiteSpace(settings.OpenSubtitlesApiKey)` else `Podnapisi`.
- Route search and download through the resolved provider (only computing `OpenSubtitlesHasher` when using `OpenSubtitles`).

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test --filter SubtitleCoordinatorTests`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/VPVIP/Services/SubtitleCoordinator.cs tests/VPVIP.Tests/Services/SubtitleCoordinatorTests.cs
git commit -m "feat: route SubtitleCoordinator between OpenSubtitles and Podnapisi"
```

---

### Task 4: Preferences & Subtitle Search UI Wiring

**Files:**
- Modify: `src/VPVIP/MainWindow.Subtitles.cs`
- Modify: `src/VPVIP/Views/SettingsWindow.xaml`
- Modify: `src/VPVIP/Views/SettingsWindow.xaml.cs`
- Modify: `src/VPVIP/Views/SubtitleSearchWindow.xaml`
- Modify: `src/VPVIP/Views/SubtitleSearchWindow.xaml.cs`

**Interfaces:**
- Consumes: `PodnapisiClient`, `SubtitleCoordinator.ResolveProvider`, `AppSettings.SubtitleProvider`, `SubtitleCandidate.Provider`, `SubtitleCandidate.ExternalId`

- [ ] **Step 1: Wire `_podnapisiClient` in `MainWindow.Subtitles.cs`**

Create `private readonly PodnapisiClient _podnapisiClient = new(SharedHttpClient);` and pass it to `SubtitleCoordinator` and `SubtitleSearchWindow`.

- [ ] **Step 2: Add Subtitle Source selector to `SettingsWindow.xaml` & `SettingsWindow.xaml.cs`**

Add a `ComboBox` (`x:Name="SubtitleProviderCombo"`) with items tagged `"auto"` (`Auto (OpenSubtitles API if key set, else Podnapisi)`), `"opensubtitles"` (`OpenSubtitles API (Key required)`), `"podnapisi"` (`Podnapisi (No API Key)`), initialized from `UpdatedSettings.SubtitleProvider` and saved in `Save_Click`.

- [ ] **Step 3: Add Source selector & provider download routing to `SubtitleSearchWindow.xaml` & `SubtitleSearchWindow.xaml.cs`**

- Accept `PodnapisiClient podnapisiClient` in `SubtitleSearchWindow` constructor (with optional default for safety if needed).
- Add a compact `ComboBox` (`x:Name="SourceCombo"`) with `Auto`, `OpenSubtitles`, `Podnapisi` initialized from `settings.SubtitleProvider`.
- In `RunSearchAsync`, resolve provider from `SourceCombo` + `_settings.OpenSubtitlesApiKey`, and call either `_client.SearchAsync` or `_podnapisiClient.SearchAsync`.
- In `DownloadSelectedAsync`, download based on `candidate.Provider` (`Podnapisi` -> `_podnapisiClient.DownloadSubtitleAsync(candidate.ExternalId!, ct)`, `OpenSubtitles` -> `_client.DownloadSubtitleAsync(candidate.FileId, _settings.OpenSubtitlesApiKey, ct)`).

- [ ] **Step 4: Build and run full test suite**

Run: `dotnet test`
Expected: All tests pass, 0 build errors.

- [ ] **Step 5: Commit**

```bash
git add src/VPVIP/MainWindow.Subtitles.cs src/VPVIP/Views/SettingsWindow.xaml src/VPVIP/Views/SettingsWindow.xaml.cs src/VPVIP/Views/SubtitleSearchWindow.xaml src/VPVIP/Views/SubtitleSearchWindow.xaml.cs
git commit -m "feat: add Subtitle Source selector in Preferences and Subtitle Search window"
```
