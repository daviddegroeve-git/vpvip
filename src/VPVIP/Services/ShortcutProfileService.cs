using System.Text.Json;
using System.Text.Json.Serialization;

namespace VPVIP.Services;

public sealed record ShortcutImportResult(
    bool Success,
    int AppliedCount,
    IReadOnlyList<string> Warnings,
    string? ErrorMessage);

public static class ShortcutProfileService
{
    private const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private sealed class ShortcutProfileDto
    {
        [JsonPropertyName("version")]
        public int Version { get; set; } = CurrentVersion;

        [JsonPropertyName("shortcuts")]
        public Dictionary<string, string>? Shortcuts { get; set; }
    }

    public static string ExportToJson(IReadOnlyDictionary<string, string>? overrides)
    {
        var exported = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var def in ShortcutService.Catalog)
        {
            exported[def.Id] = ShortcutService.GetEffectiveGesture(def.Id, overrides);
        }

        var dto = new ShortcutProfileDto
        {
            Version = CurrentVersion,
            Shortcuts = exported
        };

        return JsonSerializer.Serialize(dto, JsonOptions);
    }

    public static ShortcutImportResult ImportAndMerge(string json, IDictionary<string, string> workingOverrides)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new ShortcutImportResult(false, 0, [], "Shortcut profile file is empty.");

        ShortcutProfileDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<ShortcutProfileDto>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            return new ShortcutImportResult(false, 0, [], $"Invalid JSON shortcut profile: {ex.Message}");
        }

        if (dto?.Shortcuts is null)
            return new ShortcutImportResult(false, 0, [], "Shortcut profile is missing the 'shortcuts' object.");

        var validIds = ShortcutService.Catalog.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var warnings = new List<string>();
        var applied = 0;

        foreach (var (actionId, rawGesture) in dto.Shortcuts)
        {
            if (!validIds.Contains(actionId))
            {
                warnings.Add($"Unknown action '{actionId}' skipped.");
                continue;
            }

            var gesture = (rawGesture ?? string.Empty).Trim();
            if (gesture.Length == 0)
            {
                workingOverrides[actionId] = string.Empty;
                applied++;
                continue;
            }

            var (mods, keyToken) = KeyboardMapBuilder.ParseGesture(gesture);
            if (string.IsNullOrEmpty(keyToken))
            {
                warnings.Add($"Invalid gesture '{gesture}' for '{actionId}' skipped.");
                continue;
            }

            if (ShortcutConflictHelper.IsLockedKey(keyToken) || ShortcutConflictHelper.IsModifierKey(keyToken))
            {
                warnings.Add($"Locked/modifier key '{gesture}' for '{actionId}' skipped.");
                continue;
            }

            var normalized = ShortcutConflictHelper.FormatGesture(ShortcutConflictHelper.ParseModifiers(mods), keyToken);
            workingOverrides[actionId] = normalized;
            applied++;
        }

        return new ShortcutImportResult(true, applied, warnings, null);
    }
}
