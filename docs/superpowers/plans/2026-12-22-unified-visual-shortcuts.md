# Unified Visual Shortcuts Editor Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Unify shortcut viewing and editing into `ShortcutsWindow` with action-first selection, red occupancy highlighting, conflict warnings with free-key suggestions and override, physical + visual key binding, Reset Defaults, and JSON Import/Export.

**Architecture:** Extract pure, unit-tested services for conflict/occupancy/suggestions (`ShortcutConflictHelper`) and JSON profile Import/Export (`ShortcutProfileService`), add skin-aware red/selected keycap brushes to all three XAML themes, upgrade `ShortcutsWindow` to support both hover-inspect and interactive assignment modes, and remove the duplicate Shortcuts tab from `SettingsWindow`.

**Tech Stack:** C# (.NET 11 WPF), `System.Text.Json`, xUnit (`tests/VPVIP.Tests`).

**Spec:** [docs/superpowers/specs/2026-12-22-unified-visual-shortcuts-design.md](file:///c:/devdav/VPVIP/docs/superpowers/specs/2026-12-22-unified-visual-shortcuts-design.md)

## Global Constraints

- Target framework: `net11.0-windows` (WPF).
- All three skins (`SkinObsidianSpatial.xaml`, `SkinAetherEditorial.xaml`, `SkinKineticHud.xaml`) must define matching resource keys for any new keycap brushes.
- Locked/non-remappable keys: `Escape` (in all modifier states), `Tab`, `LWin`, `RWin`, `Apps`, `CapsLock`. `Return` and `Back` are remappable.
- Import **merges** valid entries into the current working shortcuts; invalid JSON is rejected without modifying the working copy; unknown IDs, invalid gestures, or locked keys are skipped with a summary warning.
- Both visual keyboard clicks and physical `PreviewKeyDown` presses must work identically when an action is selected.

## Review Focus

- **Clearing a default shortcut then exporting/importing**: Exporting an action whose default gesture was cleared (`""`) must serialize `""`, and importing it must clear that action's binding rather than falling back to the catalog default.
- **Modifier-keycap click vs. assignment**: Clicking `LeftCtrl`/`RightCtrl`/`LeftShift`/`RightShift`/`LeftAlt`/`RightAlt` on the visual keyboard in assignment mode must toggle the modifier pill and refresh red occupancy, never bind a bare modifier key.
- **Self-conflict check**: Clicking the key already bound to the *currently selected* action with the same modifiers must be treated as a no-op/re-confirm, not a conflict warning against itself.
- **Physical `Escape` / `Space` / `Enter` / `Tab` in assignment mode**: Pressing `Escape` while an action is selected must deselect/dismiss rather than attempting to bind `Escape`; pressing `Space`/`Return` when the keyboard/window has focus must bind `Space`/`Return` rather than activating a focused button.
- **Case-insensitive gesture matching**: Conflicts and occupancy must match gestures case-insensitively (e.g., `"ctrl+o"` and `"Ctrl+O"` are the same binding).

---

### Task 1: Occupancy, Conflict Detection, and Free-Key Suggestions (`ShortcutConflictHelper`)

**Files:**
- Create: `src/VPVIP/Services/ShortcutConflictHelper.cs`
- Test: `tests/VPVIP.Tests/Services/ShortcutConflictHelperTests.cs`

**Interfaces:**
- Consumes: `ShortcutService.Catalog`, `ShortcutService.GetEffectiveGesture`, `KeyboardMapBuilder.Build`, `KeyboardMapBuilder.ParseGesture`
- Produces:
  - `public sealed record ShortcutConflict(string ActionId, string DisplayName, string Gesture, bool IsLocked);`
  - `public static class ShortcutConflictHelper`
    - `bool IsLockedKey(string keyToken)`
    - `string FormatGesture(ModifierKeys modifiers, string keyToken)`
    - `IReadOnlySet<string> GetOccupiedKeys(IReadOnlyDictionary<string, string>? overrides, ModifierKeys modifiers, string? excludeActionId = null)`
    - `ShortcutConflict? FindConflict(IReadOnlyDictionary<string, string>? overrides, string gesture, string? excludeActionId = null)`
    - `IReadOnlyList<string> SuggestFreeKeys(IReadOnlyDictionary<string, string>? overrides, ModifierKeys modifiers, int maxCount = 5, string? excludeActionId = null)`

- [ ] **Step 1: Write the failing tests in `tests/VPVIP.Tests/Services/ShortcutConflictHelperTests.cs`**

Test cases to include:
- `GetOccupiedKeys_MarksDefaultDirectKeysAndLockedKeys`: with `ModifierKeys.None`, returns `"Space"`, `"M"`, `"Left"`, `"Escape"`, `"Tab"`, `"LWin"`, `"CapsLock"` (case-insensitive), and does not include `"Ctrl+O"`'s `"O"`.
- `GetOccupiedKeys_FiltersByActiveModifiers`: with `ModifierKeys.Control`, includes `"O"` and `"L"` (from `Ctrl+O`, `Ctrl+L`), does not include `"Space"`, and still includes `"Escape"` (locked in all modifier states).
- `GetOccupiedKeys_ExcludesSelectedAction`: excluding `ShortcutIds.Mute` with `ModifierKeys.None` omits `"M"` from occupied keys.
- `FindConflict_ReturnsExistingActionOrLocked_AndIgnoresSelf`: returns `ShortcutIds.PlayPause` for `"Space"`, returns `IsLocked = true` for `"Ctrl+Escape"`, returns `null` when `excludeActionId` is `ShortcutIds.PlayPause`.
- `SuggestFreeKeys_ReturnsUnoccupiedRemappableKeys`: returns up to `maxCount` keys not in `GetOccupiedKeys` and not in locked/modifier tokens.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj --filter ShortcutConflictHelperTests`
Expected: FAIL (type `ShortcutConflictHelper` does not exist).

- [ ] **Step 3: Implement `ShortcutConflictHelper` in `src/VPVIP/Services/ShortcutConflictHelper.cs`**

Use `KeyboardMapBuilder.Build(null).Keycaps` to enumerate remappable visual key tokens (excluding `KeyVisualKind.Modifier` except `Return` and `Back`, and excluding locked keys `Escape`, `Tab`, `LWin`, `RWin`, `Apps`, `CapsLock`). Normalize modifier ordering to `Ctrl+Alt+Shift+<Key>` matching `ShortcutService.FormatGesture`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj --filter ShortcutConflictHelperTests`
Expected: PASS (all 5 tests pass).

- [ ] **Step 5: Commit**

```bash
git add src/VPVIP/Services/ShortcutConflictHelper.cs tests/VPVIP.Tests/Services/ShortcutConflictHelperTests.cs
git commit -m "feat: add ShortcutConflictHelper for occupancy, conflicts, and free key suggestions"
```

---

### Task 2: JSON Profile Export & Import (`ShortcutProfileService`)

**Files:**
- Create: `src/VPVIP/Services/ShortcutProfileService.cs`
- Test: `tests/VPVIP.Tests/Services/ShortcutProfileServiceTests.cs`

**Interfaces:**
- Consumes: `ShortcutService.Catalog`, `ShortcutService.GetEffectiveGesture`, `ShortcutConflictHelper.IsLockedKey`, `KeyboardMapBuilder.ParseGesture`
- Produces:
  - `public sealed record ShortcutImportResult(bool Success, int AppliedCount, IReadOnlyList<string> Warnings, string? ErrorMessage);`
  - `public static class ShortcutProfileService`
    - `string ExportToJson(IReadOnlyDictionary<string, string>? overrides)`
    - `ShortcutImportResult ImportAndMerge(string json, IDictionary<string, string> workingOverrides)`

- [ ] **Step 1: Write the failing tests in `tests/VPVIP.Tests/Services/ShortcutProfileServiceTests.cs`**

Test cases to include:
- `ExportToJson_IncludesAllCatalogActionsWithEffectiveGesturesAndClearedOverrides`: clears `ShortcutIds.Mute` (`""`) and overrides `ShortcutIds.OpenFile` (`"Ctrl+K"`), exports JSON, verifies `version == 1` and all `ShortcutService.Catalog.Count` entries are present with `"Mute": ""` and `"OpenFile": "Ctrl+K"`.
- `ImportAndMerge_MergesValidEntriesAndLeavesOmittedUnchanged`: starts with `workingOverrides` containing `PlayPause = "P"`, imports JSON updating only `OpenFile = "Ctrl+K"` and clearing `Mute = ""`, verifies `PlayPause` remains `"P"`, `OpenFile` is `"Ctrl+K"`, and `Mute` is `""`.
- `ImportAndMerge_SkipsUnknownIdsAndLockedKeysWithWarnings`: imports JSON containing `"Unknown.Action": "X"`, `"File.OpenFile": "Escape"`, and `"Audio.Mute": "K"`, verifies `Success == true`, `AppliedCount == 1`, `Warnings.Count == 2`, and `Mute` is updated to `"K"`.
- `ImportAndMerge_RejectsInvalidJsonWithoutMutatingWorkingCopy`: passes malformed JSON, verifies `Success == false`, `ErrorMessage != null`, and `workingOverrides` is unchanged.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj --filter ShortcutProfileServiceTests`
Expected: FAIL (type `ShortcutProfileService` does not exist).

- [ ] **Step 3: Implement `ShortcutProfileService` in `src/VPVIP/Services/ShortcutProfileService.cs`**

Use `System.Text.Json` with `WriteIndented = true` and camelCase properties (`version`, `shortcuts`). Validate `shortcuts` dictionary is non-null; for each entry, verify `actionId` exists in `ShortcutService.Catalog`, allow `""` (explicitly cleared), otherwise parse gesture via `KeyboardMapBuilder.ParseGesture` and reject locked keys (`ShortcutConflictHelper.IsLockedKey`).

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/VPVIP.Tests/VPVIP.Tests.csproj --filter ShortcutProfileServiceTests`
Expected: PASS (all 4 tests pass).

- [ ] **Step 5: Commit**

```bash
git add src/VPVIP/Services/ShortcutProfileService.cs tests/VPVIP.Tests/Services/ShortcutProfileServiceTests.cs
git commit -m "feat: add ShortcutProfileService for JSON export and merge-import"
```

---

### Task 3: Skin Theme Brushes for Occupied & Selected Keys

**Files:**
- Modify: `src/VPVIP/Themes/SkinObsidianSpatial.xaml`
- Modify: `src/VPVIP/Themes/SkinAetherEditorial.xaml`
- Modify: `src/VPVIP/Themes/SkinKineticHud.xaml`

**Interfaces:**
- Produces XAML `SolidColorBrush` resources in all 3 skins:
  - `KeycapOccupiedBgBrush` (red-tinted background for occupied keys in assignment mode)
  - `KeycapOccupiedBorderBrush` (crisp red border for occupied keys)
  - `KeycapSelectedBorderBrush` (distinct highlight border for the key currently bound to the selected action)

- [ ] **Step 1: Add `KeycapOccupiedBgBrush`, `KeycapOccupiedBorderBrush`, and `KeycapSelectedBorderBrush` to all three skin files**

Place them right after `KeycapModifierBgBrush` in each theme file (`#33EF4444` / `#EF4444` for red occupied, and skin-appropriate bright highlight or `#22C55E` green for selected-action key).

- [ ] **Step 2: Build the app to verify XAML compiles cleanly**

Run: `dotnet build src/VPVIP/VPVIP.csproj`
Expected: Build succeeded with 0 errors.

- [ ] **Step 3: Commit**

```bash
git add src/VPVIP/Themes/SkinObsidianSpatial.xaml src/VPVIP/Themes/SkinAetherEditorial.xaml src/VPVIP/Themes/SkinKineticHud.xaml
git commit -m "style: add occupied and selected keycap brushes to all skins"
```

---

### Task 4: Upgrade `ShortcutsWindow` into the Unified Interactive Visual Editor

**Files:**
- Modify: `src/VPVIP/Views/ShortcutsWindow.xaml`
- Modify: `src/VPVIP/Views/ShortcutsWindow.xaml.cs`

**Interfaces:**
- Consumes: `ShortcutService`, `KeyboardMapBuilder`, `ShortcutConflictHelper`, `ShortcutProfileService`
- Produces:
  - `public Dictionary<string, string> UpdatedShortcuts { get; private set; }` on `ShortcutsWindow` (populated when user clicks **Save** and `DialogResult = true`).

- [ ] **Step 1: Update `ShortcutsWindow.xaml` layout**

Add:
- **Assignment Toolbar** above the Viewbox:
  - Action `ComboBox` (or searchable selector) listing `"View Only (Inspect Mode)"` plus all `ShortcutService.Catalog` items formatted as `"[Section] DisplayName (CurrentGesture)"`.
  - Modifier `ToggleButton`s: `Ctrl`, `Shift`, `Alt`.
  - `Clear` button (unbinds selected action) and `Done / Inspect` button (deselects action).
- **Conflict Warning Banner** (collapsed by default) between the toolbar/canvas and inspector:
  - Warning text (`"<Gesture> is currently assigned to '<ActionName>'."`), clickable suggestion chips (`WrapPanel`), **Override** button, and **Dismiss** button.
- **Footer Buttons**:
  - Left: **Import...**, **Export...**, **Reset Defaults**.
  - Right: **Cancel**, **Save** (`PrimaryTransportButtonStyle`).

- [ ] **Step 2: Implement interactive assignment, red occupancy, physical key capture, conflict resolution, and Import/Export in `ShortcutsWindow.xaml.cs`**

Key behaviors:
- Maintain `_workingShortcuts = new Dictionary<string, string>(shortcutOverrides ?? ..., StringComparer.OrdinalIgnoreCase)`.
- Recompute `_layout = KeyboardMapBuilder.Build(_workingShortcuts)` and re-render `MapCanvas` whenever bindings change.
- When an action is selected:
  - Highlight occupied keys (`ShortcutConflictHelper.GetOccupiedKeys(_workingShortcuts, ActiveModifiers, _selectedActionId)`) using `KeycapOccupiedBgBrush` and `KeycapOccupiedBorderBrush`.
  - Highlight the selected action's current key (when its modifiers match `ActiveModifiers`) with `KeycapSelectedBorderBrush`.
  - Clicking `LeftCtrl`/`RightCtrl`/`LeftShift`/`RightShift`/`LeftAlt`/`RightAlt` keycaps toggles the corresponding modifier `ToggleButton` and refreshes occupancy.
  - Clicking any remappable keycap or pressing a key in `Window_PreviewKeyDown`:
    - `Key.Escape` on physical keyboard deselects the action (or dismisses conflict banner) and marks `e.Handled = true`.
    - Otherwise formats `<ActiveModifiers>+<KeyToken>` (or uses physical `e.KeyboardDevice.Modifiers` if held, synced to pills), calls `ShortcutConflictHelper.FindConflict`.
    - If `null`: sets `_workingShortcuts[_selectedActionId] = gesture`, refreshes map & dropdown, hides conflict banner.
    - If conflict: shows conflict banner with conflicting action name, `SuggestFreeKeys` clickable chips, and **Override** button (which sets `_workingShortcuts[conflict.ActionId] = ""` if not locked, and sets `_workingShortcuts[_selectedActionId] = gesture`).
- Wire **Reset Defaults**, **Export...** (`SaveFileDialog` `.json`), **Import...** (`OpenFileDialog` `.json` calling `ShortcutProfileService.ImportAndMerge`), **Save** (`UpdatedShortcuts = ...; DialogResult = true`), and **Cancel** (`DialogResult = false`).

- [ ] **Step 3: Build and verify**

Run: `dotnet build src/VPVIP/VPVIP.csproj`
Expected: Build succeeded with 0 errors.

- [ ] **Step 4: Commit**

```bash
git add src/VPVIP/Views/ShortcutsWindow.xaml src/VPVIP/Views/ShortcutsWindow.xaml.cs
git commit -m "feat: turn ShortcutsWindow into unified visual shortcut editor"
```

---

### Task 5: Remove Duplicate Shortcuts Tab from `SettingsWindow` & Wire `MainWindow`

**Files:**
- Modify: `src/VPVIP/Views/SettingsWindow.xaml`
- Modify: `src/VPVIP/Views/SettingsWindow.xaml.cs`
- Modify: `src/VPVIP/MainWindow.Subtitles.cs`

**Interfaces:**
- Consumes: `ShortcutsWindow.UpdatedShortcuts`

- [ ] **Step 1: Remove the `Shortcuts` `TabItem` from `SettingsWindow.xaml` and its shortcut-editing code from `SettingsWindow.xaml.cs`**

Remove `ShortcutsPanel`, `ToggleAdvancedBtn`, `ShortcutsHintText`, `ResetShortcuts_Click`, `RebuildShortcutsList`, `CreateShortcutRow`, `_workingShortcuts`, and `initialTabIndex` if no longer needed (check `SubtitleSearchWindow.xaml.cs:218` to keep constructor compatibility if it passes `initialTabIndex: 0`).

- [ ] **Step 2: Update `OnShortcutsRequested` in `src/VPVIP/MainWindow.Subtitles.cs`**

When `dlg.ShowDialog() == true`, copy `dlg.UpdatedShortcuts` into `_settings.Shortcuts`, call `ApplySettingsToUi()`, and `await _settingsService.SaveAsync(_settings)` (matching `OnPreferencesRequested`).

- [ ] **Step 3: Run full test suite and release build**

Run: `dotnet test VPVIP.slnx; dotnet build src/VPVIP/VPVIP.csproj -c Release`
Expected: All unit tests pass (0 failed) and Release build succeeds with 0 errors.

- [ ] **Step 4: Commit**

```bash
git add src/VPVIP/Views/SettingsWindow.xaml src/VPVIP/Views/SettingsWindow.xaml.cs src/VPVIP/MainWindow.Subtitles.cs
git commit -m "refactor: unify shortcuts editing into ShortcutsWindow and remove duplicate tab"
```
