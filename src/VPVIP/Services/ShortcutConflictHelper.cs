using System.Windows.Input;

namespace VPVIP.Services;

public sealed record ShortcutConflict(
    string ActionId,
    string DisplayName,
    string Gesture,
    bool IsLocked);

public static class ShortcutConflictHelper
{
    private static readonly HashSet<string> LockedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Escape", "Tab", "LWin", "RWin", "Apps", "CapsLock"
    };

    private static readonly HashSet<string> ModifierOnlyKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Ctrl", "Alt", "Shift",
        "LeftCtrl", "RightCtrl", "LeftShift", "RightShift", "LeftAlt", "RightAlt"
    };

    private static readonly Lazy<IReadOnlyList<string>> RemappableKeyTokens = new(() =>
    {
        var layout = KeyboardMapBuilder.Build(null);
        return layout.Keycaps
            .Where(k => !IsLockedKey(k.KeyToken) && !IsModifierKey(k.KeyToken))
            .Select(k => k.KeyToken)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    });

    public static bool IsLockedKey(string keyToken) =>
        !string.IsNullOrWhiteSpace(keyToken) && LockedKeys.Contains(keyToken.Trim());

    public static bool IsModifierKey(string keyToken) =>
        !string.IsNullOrWhiteSpace(keyToken) && ModifierOnlyKeys.Contains(keyToken.Trim());

    public static string FormatGesture(ModifierKeys modifiers, string keyToken)
    {
        var parts = new List<string>(4);
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(keyToken);
        return string.Join("+", parts);
    }

    public static ModifierKeys ParseModifiers(IReadOnlyList<string> modifierNames)
    {
        var mods = ModifierKeys.None;
        foreach (var mod in modifierNames)
        {
            if (mod.Equals("Ctrl", StringComparison.OrdinalIgnoreCase))
                mods |= ModifierKeys.Control;
            else if (mod.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                mods |= ModifierKeys.Alt;
            else if (mod.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                mods |= ModifierKeys.Shift;
        }
        return mods;
    }

    public static IReadOnlySet<string> GetOccupiedKeys(
        IReadOnlyDictionary<string, string>? overrides,
        ModifierKeys modifiers,
        string? excludeActionId = null)
    {
        var occupied = new HashSet<string>(LockedKeys, StringComparer.OrdinalIgnoreCase);

        foreach (var def in ShortcutService.Catalog)
        {
            if (!string.IsNullOrEmpty(excludeActionId) &&
                string.Equals(def.Id, excludeActionId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var gesture = ShortcutService.GetEffectiveGesture(def.Id, overrides);
            if (string.IsNullOrWhiteSpace(gesture))
                continue;

            var (modNames, keyToken) = KeyboardMapBuilder.ParseGesture(gesture);
            if (string.IsNullOrEmpty(keyToken))
                continue;

            if (ParseModifiers(modNames) == modifiers)
                occupied.Add(keyToken);
        }

        return occupied;
    }

    public static ShortcutConflict? FindConflict(
        IReadOnlyDictionary<string, string>? overrides,
        string gesture,
        string? excludeActionId = null)
    {
        if (string.IsNullOrWhiteSpace(gesture))
            return null;

        var (modNames, keyToken) = KeyboardMapBuilder.ParseGesture(gesture);
        if (string.IsNullOrEmpty(keyToken))
            return null;

        if (IsLockedKey(keyToken))
            return new ShortcutConflict("BuiltIn.Locked", $"System / Built-in ({keyToken})", gesture, IsLocked: true);

        var targetMods = ParseModifiers(modNames);
        foreach (var def in ShortcutService.Catalog)
        {
            if (!string.IsNullOrEmpty(excludeActionId) &&
                string.Equals(def.Id, excludeActionId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var existing = ShortcutService.GetEffectiveGesture(def.Id, overrides);
            if (string.IsNullOrWhiteSpace(existing))
                continue;

            var (existingMods, existingKey) = KeyboardMapBuilder.ParseGesture(existing);
            if (ParseModifiers(existingMods) == targetMods &&
                string.Equals(existingKey, keyToken, StringComparison.OrdinalIgnoreCase))
            {
                return new ShortcutConflict(def.Id, def.DisplayName, existing, IsLocked: false);
            }
        }

        return null;
    }

    public static IReadOnlyList<string> SuggestFreeKeys(
        IReadOnlyDictionary<string, string>? overrides,
        ModifierKeys modifiers,
        int maxCount = 5,
        string? excludeActionId = null)
    {
        if (maxCount <= 0)
            return [];

        var occupied = GetOccupiedKeys(overrides, modifiers, excludeActionId);
        var candidates = RemappableKeyTokens.Value
            .Where(k => !occupied.Contains(k))
            .OrderBy(GetSuggestionPriority)
            .ThenBy(k => k, StringComparer.OrdinalIgnoreCase)
            .Take(maxCount)
            .ToList();

        return candidates;
    }

    private static int GetSuggestionPriority(string keyToken)
    {
        if (keyToken.Length == 1 && char.IsLetter(keyToken[0])) return 0;
        if (keyToken.Length == 1 && char.IsDigit(keyToken[0])) return 1;
        if (keyToken.StartsWith("F", StringComparison.OrdinalIgnoreCase) && int.TryParse(keyToken[1..], out _)) return 2;
        return 3;
    }
}
