using System.Text.Json;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class ShortcutProfileServiceTests
{
    [Fact]
    public void ExportToJson_IncludesAllCatalogActionsWithEffectiveGesturesAndClearedOverrides()
    {
        var overrides = new Dictionary<string, string>
        {
            [ShortcutIds.Mute] = "",
            [ShortcutIds.OpenFile] = "Ctrl+K"
        };

        var json = ShortcutProfileService.ExportToJson(overrides);
        using var doc = JsonDocument.Parse(json);

        Assert.Equal(1, doc.RootElement.GetProperty("version").GetInt32());
        var shortcuts = doc.RootElement.GetProperty("shortcuts");
        Assert.Equal(ShortcutService.Catalog.Count, shortcuts.EnumerateObject().Count());
        Assert.Equal("", shortcuts.GetProperty(ShortcutIds.Mute).GetString());
        Assert.Equal("Ctrl+K", shortcuts.GetProperty(ShortcutIds.OpenFile).GetString());
        Assert.Equal("Space", shortcuts.GetProperty(ShortcutIds.PlayPause).GetString());
    }

    [Fact]
    public void ImportAndMerge_MergesValidEntriesAndLeavesOmittedUnchanged()
    {
        var working = new Dictionary<string, string>
        {
            [ShortcutIds.PlayPause] = "P"
        };

        var json = """
        {
          "version": 1,
          "shortcuts": {
            "File.OpenFile": "Ctrl+K",
            "Audio.Mute": ""
          }
        }
        """;

        var result = ShortcutProfileService.ImportAndMerge(json, working);

        Assert.True(result.Success);
        Assert.Equal(2, result.AppliedCount);
        Assert.Empty(result.Warnings);
        Assert.Equal("P", working[ShortcutIds.PlayPause]);
        Assert.Equal("Ctrl+K", working[ShortcutIds.OpenFile]);
        Assert.Equal("", working[ShortcutIds.Mute]);
    }

    [Fact]
    public void ImportAndMerge_SkipsUnknownIdsAndLockedKeysWithWarnings()
    {
        var working = new Dictionary<string, string>();
        var json = """
        {
          "version": 1,
          "shortcuts": {
            "Unknown.Action": "X",
            "File.OpenFile": "Escape",
            "Audio.Mute": "K"
          }
        }
        """;

        var result = ShortcutProfileService.ImportAndMerge(json, working);

        Assert.True(result.Success);
        Assert.Equal(1, result.AppliedCount);
        Assert.Equal(2, result.Warnings.Count);
        Assert.Equal("K", working[ShortcutIds.Mute]);
        Assert.False(working.ContainsKey("Unknown.Action"));
        Assert.False(working.ContainsKey(ShortcutIds.OpenFile));
    }

    [Fact]
    public void ImportAndMerge_RejectsInvalidJsonWithoutMutatingWorkingCopy()
    {
        var working = new Dictionary<string, string>
        {
            [ShortcutIds.PlayPause] = "P"
        };

        var result = ShortcutProfileService.ImportAndMerge("{ not valid json", working);

        Assert.False(result.Success);
        Assert.NotNull(result.ErrorMessage);
        Assert.Single(working);
        Assert.Equal("P", working[ShortcutIds.PlayPause]);
    }
}
