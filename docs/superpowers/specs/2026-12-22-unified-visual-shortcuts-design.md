# Unified Visual Shortcuts Editor Design

## Intent & Why

Currently, VPVIP splits shortcut management across two separate windows:
- **Edit → Preferences → Shortcuts** (`SettingsWindow`): a text-based list for editing/rebinding shortcuts and resetting defaults.
- **Help → Shortcuts & Mouse Controls** (`ShortcutsWindow`): a read-only visual keyboard, arrow, and mouse map (`1160×700`) with a button that jumps to `SettingsWindow`.

Users expect a single, unified place where they can both **see** the keyboard/mouse layout and **edit** shortcuts directly on the visual keyboard, with support for resetting to defaults and saving/loading personal shortcut profiles.

## Goals

1. **Single unified window (`ShortcutsWindow`)**: Combine viewing and editing into `ShortcutsWindow` (`1160×700`), accessible from **Help → Shortcuts & Mouse Controls** (and optionally a button in Preferences if kept, while removing the duplicate text-list tab from `SettingsWindow`).
2. **Action-first visual & physical assignment**:
   - User selects a function/action from a searchable/grouped action selector.
   - User can toggle modifier pills (`Ctrl`, `Shift`, `Alt`) for the target binding (or click `Ctrl`/`Shift`/`Alt` keycaps directly on the visual keyboard to toggle them), and clear an action's binding (`Clear`).
   - Selecting an action immediately switches the keyboard map into **assignment mode**, highlighting all **occupied keys** (keys already bound for the currently selected modifier combination) in **red** so free keys are immediately visible.
   - While an action is selected, **both** clicking a keycap on the visual keyboard **and** pressing a key combination on the physical keyboard (`PreviewKeyDown`) trigger assignment/conflict handling.
3. **Conflict warning, suggestions, and override**:
   - Selecting a **free** key (via visual click or physical key press) assigns `<Modifiers>+<Key>` to the selected action immediately and refreshes the map.
   - Selecting an **occupied** key displays an inline warning banner naming the currently assigned action, offers clickable **free-key suggestions** (e.g., nearby or unmapped keys for the active modifiers), and provides an **Override** button to reassign the key (clearing the previous action's binding and assigning it to the selected action).
   - Locked/system keys (`Esc` in all modifier states, `Tab`, `LWin`/`RWin`, `Apps`, `CapsLock`) are non-remappable and cannot be overridden; `Return` and `Back` are remappable.
4. **Reset, Export, Import, Save & Cancel**:
   - **Reset Defaults**: Restores all actions to their default gestures in the working copy.
   - **Export...**: Saves all catalog actions with their current effective gestures to a `.json` profile file via a standard Save File dialog.
   - **Import...**: Loads a `.json` shortcut profile file via a standard Open File dialog, **merges** valid entries into the current working shortcuts (leaving omitted actions unchanged), skips/warns on invalid gestures or locked keys, and refreshes the map.
   - **Save / Cancel**: `Save` commits the working shortcut dictionary to `AppSettings.Shortcuts`, persists via `SettingsService`, and updates `MainWindow` immediately; `Cancel` discards unsaved edits.

## Non-Goals & Anti-Goals

- **Non-goal**: Remapping mouse controls (scroll wheel, double-click, seek zones, drag & drop); the Mouse Controls strip remains informational.
- **Non-goal**: Supporting multiple simultaneous bindings per action or chorded (two-step) shortcuts.
- **Anti-goal**: Cramping the full keyboard map into the `580×500` `SettingsWindow`.

## Approaches Considered

1. **Approach A — Unified `ShortcutsWindow` as the single shortcuts screen (Selected)**
   - Upgrade `ShortcutsWindow` (`1160×700`) into the full interactive visual editor.
   - Remove the text-list `Shortcuts` tab from `SettingsWindow` (`580×500`), keeping `SettingsWindow` focused on General & Subtitles (with an optional "Visual Shortcut Map..." link/button if helpful, or relying on the Help menu).
   - *Trade-off*: Gives the keyboard map, action selector, and conflict bar ample space without bloating `SettingsWindow`.
2. **Approach B — Expand `SettingsWindow` to `1160×700` and embed the visual keyboard in its Shortcuts tab**
   - *Rejected*: Forces the compact General & Subtitles tab into an oversized `1160×700` window.

## Architecture & Components

### 1. Data & Profile Persistence (`ShortcutService` / `ShortcutProfileService`)
- **Working Copy**: `ShortcutsWindow` edits a mutable `Dictionary<string, string>` initialized from `AppSettings.Shortcuts` (storing overrides, or effective gestures normalized against `ShortcutService.Catalog` defaults—using the same `AppSettings.Shortcuts` override semantics already used by `SettingsWindow` and `MainWindow`).
- **JSON Profile Format** *(builder call: self-contained export, skip-and-warn on bad entries)*: Export serializes `version: 1` and `shortcuts: Dictionary<string, string>` containing all `ShortcutService.Catalog` actions and their effective gestures (including `""` for explicitly cleared actions). On Import, valid entries are **merged** into the current working shortcuts; unknown action IDs, unparseable gestures, or locked keys are skipped with a summary warning, and invalid JSON is rejected without modifying the working copy.
- **Occupancy, Locked Keys & Suggestions Helper** (in `KeyboardMapBuilder` or a dedicated `ShortcutConflictHelper` in `VPVIP.Services`):
  - *(Builder call: locked key set)* Locked/non-remappable keys: `Escape` (all modifier states), `Tab`, `LWin`/`RWin`, `Apps`, `CapsLock`. `Return` and `Back` are remappable; clicking `Ctrl`/`Shift`/`Alt` keycaps toggles the modifier pills.
  - Given the current working bindings, active modifiers (`Ctrl`, `Shift`, `Alt`), and selected `actionId`:
    - `GetOccupiedKeys(bindings, modifiers, excludeActionId?)`: returns the set of physical key tokens already bound to another action under that exact modifier combination (plus locked keys).
    - `FindConflict(bindings, gesture, excludeActionId)`: returns the conflicting `ShortcutDefinition` (or built-in/locked reason) if any.
    - `SuggestFreeKeys(bindings, modifiers, maxCount = 5)`: returns up to 5 free, remappable key tokens from the visual keyboard layout for the active modifiers.

### 2. UI & Interaction (`ShortcutsWindow.xaml` / `ShortcutsWindow.xaml.cs`)
- **Top / Side Action Selector**:
  - ComboBox or searchable list grouped by `Section` (`Playback`, `Audio`, `View`, `File`, `Subtitles`, `Edit`), showing each action's display name and current effective gesture.
  - Modifier toggle buttons (`Ctrl`, `Shift`, `Alt`) synced to the selected action's current modifiers when selected, plus a **Clear** button to unbind the selected action.
  - A **"View Only / Deselect"** option (or Escape/deselect) so the user can return to normal hover-inspection mode at any time.
- **Interactive Keyboard Canvas**:
  - **Normal mode** (no action selected): Existing hover-inspect behavior with `KeycapActiveBgBrush` / `KeycapComboBgBrush` and callouts.
  - **Assignment mode** (an action is selected):
    - Occupied keys (matching the active `Ctrl`/`Shift`/`Alt` state) are styled in **red** (skin-aware danger/occupied brush or `#EF4444` tint with clear border/contrast across all 3 skins: Obsidian Spatial, Aether Editorial, Kinetic HUD).
    - The currently bound key for the selected action (if any) is distinctly highlighted (e.g., accent/selected ring).
    - Hovering any key previews the target gesture and current occupant in the Inspector bar.
    - Clicking any remappable key triggers assignment or conflict handling.
- **Conflict Warning Banner**:
  - Hidden by default; appears when the user clicks an occupied key.
  - Displays: `"<Gesture> is currently assigned to '<ActionName>'."`
  - Shows clickable suggestion chips (e.g., `Use <Key1>`, `Use <Key2>`, ...) for free keys under the same modifiers, an **Override** button (clears the other action's binding and assigns `<Gesture>` to the selected action), and a **Dismiss** button.
- **Footer Actions**:
  - Left: **Import...**, **Export...**, **Reset Defaults**.
  - Right: **Cancel**, **Save** (primary button).

### 3. `SettingsWindow` & `MainWindow` Integration
- Remove the `Shortcuts` `TabItem` and its code-behind from `SettingsWindow.xaml` / `SettingsWindow.xaml.cs`.
- Update `MainWindow.Subtitles.cs` (`OnShortcutsRequested`) so `ShortcutsWindow` receives `AppSettings.Shortcuts` and, when `ShowDialog() == true`, applies `UpdatedShortcuts` to `_settings`, calls `ApplySettingsToUi()`, and saves via `_settingsService.SaveAsync(_settings)`.
- Keep `ShortcutIds.Preferences` (`Ctrl+,`) opening `SettingsWindow` (General & Subtitles).

## Left to the Builder

- Exact XAML layout proportions inside `ShortcutsWindow` (top bar vs. left sidebar for the action selector) so the keyboard canvas remains readable at `1160×700` and `MinWidth="860"`.
- Exact skin-token brush definitions for the red occupied-key state in `SkinObsidianSpatial.xaml`, `SkinAetherEditorial.xaml`, and `SkinKineticHud.xaml`.
- Exact list/ordering of candidate keys in `SuggestFreeKeys` (e.g., preferring letter/number/function keys over punctuation).
