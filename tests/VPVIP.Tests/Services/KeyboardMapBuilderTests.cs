using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class KeyboardMapBuilderTests
{
    [Fact]
    public void Build_IncludesDefaultArrowAndDirectShortcuts()
    {
        var layout = KeyboardMapBuilder.Build(null);

        var space = Assert.Single(layout.Keycaps, k => k.KeyToken == "Space");
        Assert.True(space.HasDirectBinding);
        Assert.Contains(space.Bindings, b => b.ActionId == ShortcutIds.PlayPause);

        var left = Assert.Single(layout.Keycaps, k => k.KeyToken == "Left");
        Assert.Contains(left.Bindings, b => b.ActionId == ShortcutIds.Rewind);

        var up = Assert.Single(layout.Keycaps, k => k.KeyToken == "Up");
        Assert.Contains(up.Bindings, b => b.ActionId == ShortcutIds.VolumeUp);

        var mKey = Assert.Single(layout.Keycaps, k => k.KeyToken == "M");
        Assert.True(mKey.HasDirectBinding);
        Assert.True(mKey.HasComboBinding);
        Assert.Contains(mKey.Bindings, b => b.ActionId == ShortcutIds.Mute);
        Assert.Contains(mKey.Bindings, b => b.ActionId == ShortcutIds.MinimalMode);
        Assert.Contains(mKey.Bindings, b => b.ActionId == ShortcutIds.VideoFrame);
    }

    [Fact]
    public void Build_RespectsUserShortcutOverrides()
    {
        var overrides = new Dictionary<string, string>
        {
            [ShortcutIds.VideoFrame] = "V"
        };

        var layout = KeyboardMapBuilder.Build(overrides);

        var vKey = Assert.Single(layout.Keycaps, k => k.KeyToken == "V");
        Assert.True(vKey.HasDirectBinding);
        Assert.Contains(vKey.Bindings, b => b.ActionId == ShortcutIds.VideoFrame && b.Gesture == "V");

        var mKey = Assert.Single(layout.Keycaps, k => k.KeyToken == "M");
        Assert.DoesNotContain(mKey.Bindings, b => b.ActionId == ShortcutIds.VideoFrame);
    }

    [Fact]
    public void Build_CreatesCalloutsForAllActiveKeycaps()
    {
        var layout = KeyboardMapBuilder.Build(null);
        var activeTokens = layout.Keycaps.Where(k => k.HasBindings).Select(k => k.KeyToken).ToHashSet();
        var calloutTokens = layout.Callouts.Select(c => c.KeyToken).ToHashSet();

        Assert.Equal(activeTokens, calloutTokens);
    }

    [Fact]
    public void Build_IncludesMouseZonesAndMatchingCallouts()
    {
        var layout = KeyboardMapBuilder.Build(null);

        var zoneIds = layout.Mouse.Zones.Select(z => z.ZoneId).ToHashSet();
        var calloutIds = layout.Mouse.Callouts.Select(c => c.ZoneId).ToHashSet();

        Assert.Contains("Mouse.Left", zoneIds);
        Assert.Contains("Mouse.Right", zoneIds);
        Assert.Contains("Mouse.Wheel", zoneIds);
        Assert.Contains("Mouse.DragDrop", zoneIds);
        Assert.Equal(zoneIds, calloutIds);
    }

    [Fact]
    public void ParseGesture_HandlesTrailingPlusAndOemPunctuation()
    {
        var (mods1, key1) = KeyboardMapBuilder.ParseGesture("Ctrl++");
        Assert.Equal(["Ctrl"], mods1);
        Assert.Equal("=", key1);

        var (mods2, key2) = KeyboardMapBuilder.ParseGesture("+");
        Assert.Empty(mods2);
        Assert.Equal("=", key2);

        var (mods3, key3) = KeyboardMapBuilder.ParseGesture("Ctrl+OemOpenBrackets");
        Assert.Equal(["Ctrl"], mods3);
        Assert.Equal("[", key3);
    }
}

