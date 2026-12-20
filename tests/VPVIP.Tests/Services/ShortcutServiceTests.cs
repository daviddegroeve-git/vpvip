using System.Windows.Input;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class ShortcutServiceTests
{
    [Fact]
    public void FormatGesture_FormatsModifiersAndKey()
    {
        Assert.Equal("Space", ShortcutService.FormatGesture(Key.Space, ModifierKeys.None));
        Assert.Equal("Ctrl+O", ShortcutService.FormatGesture(Key.O, ModifierKeys.Control));
        Assert.Equal("Ctrl+Shift+S", ShortcutService.FormatGesture(Key.S, ModifierKeys.Control | ModifierKeys.Shift));
        Assert.Equal("Ctrl+,", ShortcutService.FormatGesture(Key.OemComma, ModifierKeys.Control));
    }

    [Fact]
    public void FormatGesture_ReturnsNull_ForBareModifierKeys()
    {
        Assert.Null(ShortcutService.FormatGesture(Key.LeftCtrl, ModifierKeys.Control));
        Assert.Null(ShortcutService.FormatGesture(Key.RightShift, ModifierKeys.Shift));
        Assert.Null(ShortcutService.FormatGesture(Key.LeftAlt, ModifierKeys.Alt));
    }

    [Fact]
    public void FindMatchingAction_UsesDefaults_AndRespectsUserOverrides()
    {
        var overrides = new Dictionary<string, string>();
        Assert.Equal(ShortcutIds.PlayPause, ShortcutService.FindMatchingAction(Key.Space, ModifierKeys.None, overrides));
        Assert.Equal(ShortcutIds.OpenFile, ShortcutService.FindMatchingAction(Key.O, ModifierKeys.Control, overrides));

        // Override Play/Pause to P and clear Space
        overrides[ShortcutIds.PlayPause] = "P";
        Assert.Null(ShortcutService.FindMatchingAction(Key.Space, ModifierKeys.None, overrides));
        Assert.Equal(ShortcutIds.PlayPause, ShortcutService.FindMatchingAction(Key.P, ModifierKeys.None, overrides));
    }

    [Fact]
    public void Catalog_HasCommonAndAdvancedActions_GroupedBySections()
    {
        Assert.Contains(ShortcutService.Catalog, a => a.IsCommon);
        Assert.Contains(ShortcutService.Catalog, a => !a.IsCommon);
        Assert.Contains(ShortcutService.Catalog, a => a.Section == "Playback");
        Assert.Contains(ShortcutService.Catalog, a => a.Section == "Audio");
        Assert.Contains(ShortcutService.Catalog, a => a.Section == "Subtitles");
        Assert.Contains(ShortcutService.Catalog, a => a.Section == "View");
        Assert.Contains(ShortcutService.Catalog, a => a.Section == "File");
    }

    [Fact]
    public void FindMatchingAction_ResolvesVideoFrameShortcut()
    {
        var overrides = new Dictionary<string, string>();
        Assert.Equal(
            ShortcutIds.VideoFrame,
            ShortcutService.FindMatchingAction(Key.M, ModifierKeys.Control | ModifierKeys.Shift, overrides));
    }
}
