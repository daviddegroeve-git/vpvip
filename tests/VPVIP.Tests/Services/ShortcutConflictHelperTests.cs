using System.Windows.Input;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class ShortcutConflictHelperTests
{
    [Fact]
    public void GetOccupiedKeys_MarksDefaultDirectKeysAndLockedKeys()
    {
        var occupied = ShortcutConflictHelper.GetOccupiedKeys(null, ModifierKeys.None);

        Assert.Contains("Space", occupied);
        Assert.Contains("M", occupied);
        Assert.Contains("Left", occupied);
        Assert.Contains("Escape", occupied);
        Assert.Contains("Tab", occupied);
        Assert.Contains("LWin", occupied);
        Assert.Contains("CapsLock", occupied);
        Assert.DoesNotContain("O", occupied); // Ctrl+O is Control-modified, not None
    }

    [Fact]
    public void GetOccupiedKeys_FiltersByActiveModifiers()
    {
        var occupied = ShortcutConflictHelper.GetOccupiedKeys(null, ModifierKeys.Control);

        Assert.Contains("O", occupied); // Ctrl+O
        Assert.Contains("L", occupied); // Ctrl+L
        Assert.DoesNotContain("Space", occupied);
        Assert.Contains("Escape", occupied); // Locked in all modifier states
    }

    [Fact]
    public void GetOccupiedKeys_ExcludesSelectedAction()
    {
        var occupied = ShortcutConflictHelper.GetOccupiedKeys(null, ModifierKeys.None, excludeActionId: ShortcutIds.Mute);

        Assert.DoesNotContain("M", occupied);
        Assert.Contains("Space", occupied);
    }

    [Fact]
    public void FindConflict_ReturnsExistingActionOrLocked_AndIgnoresSelf()
    {
        var playConflict = ShortcutConflictHelper.FindConflict(null, "Space");
        Assert.NotNull(playConflict);
        Assert.Equal(ShortcutIds.PlayPause, playConflict!.ActionId);
        Assert.False(playConflict.IsLocked);

        var lockedConflict = ShortcutConflictHelper.FindConflict(null, "Ctrl+Escape");
        Assert.NotNull(lockedConflict);
        Assert.True(lockedConflict!.IsLocked);

        var selfConflict = ShortcutConflictHelper.FindConflict(null, "space", excludeActionId: ShortcutIds.PlayPause);
        Assert.Null(selfConflict);
    }

    [Fact]
    public void SuggestFreeKeys_ReturnsUnoccupiedRemappableKeys()
    {
        var suggestions = ShortcutConflictHelper.SuggestFreeKeys(null, ModifierKeys.None, maxCount: 5);

        Assert.Equal(5, suggestions.Count);
        var occupied = ShortcutConflictHelper.GetOccupiedKeys(null, ModifierKeys.None);
        foreach (var key in suggestions)
        {
            Assert.DoesNotContain(key, occupied);
            Assert.False(ShortcutConflictHelper.IsLockedKey(key));
            Assert.False(ShortcutConflictHelper.IsModifierKey(key));
        }
    }

    [Theory]
    [InlineData("Ctrl")]
    [InlineData("Alt")]
    [InlineData("Shift")]
    [InlineData("RightCtrl")]
    [InlineData("RightAlt")]
    [InlineData("RightShift")]
    public void IsModifierKey_RecognizesBothLeftAndRightModifierTokens(string keyToken)
    {
        Assert.True(ShortcutConflictHelper.IsModifierKey(keyToken));
    }
}
