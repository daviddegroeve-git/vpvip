using System.Windows;
using VPVIP.Models;

namespace VPVIP.Services;

public static class SkinService
{
    public const string DefaultSkinId = "obsidian-spatial";

    private const string SkinDictionaryTagKey = "__VpvipSkinDictionary";

    public static IReadOnlyList<SkinDefinition> Catalog { get; } =
    [
        new(
            "obsidian-spatial",
            "Obsidian Spatial",
            "VisionOS smoked-glass capsules, ambient aura & Ice Cyan accents",
            "pack://application:,,,/Themes/SkinObsidianSpatial.xaml"),
        new(
            "aether-editorial",
            "Aether Editorial",
            "Quiet luxury warm obsidian, hairline Champagne Gold & editorial serif",
            "pack://application:,,,/Themes/SkinAetherEditorial.xaml"),
        new(
            "kinetic-hud",
            "Kinetic HUD",
            "Precision carbon-slate cockpit, corner reticles & Signal Mint",
            "pack://application:,,,/Themes/SkinKineticHud.xaml")
    ];

    public static string NormalizeSkinId(string? skinId)
    {
        if (string.IsNullOrWhiteSpace(skinId))
            return DefaultSkinId;

        foreach (var skin in Catalog)
        {
            if (string.Equals(skin.Id, skinId.Trim(), StringComparison.OrdinalIgnoreCase))
                return skin.Id;
        }

        return DefaultSkinId;
    }

    public static SkinDefinition GetSkin(string? skinId)
    {
        var normalized = NormalizeSkinId(skinId);
        return Catalog.First(s => s.Id == normalized);
    }

    public static SkinDefinition ApplySkin(Application? app, string? skinId)
    {
        var skin = GetSkin(skinId);
        if (app is null)
            return skin;

        var merged = app.Resources.MergedDictionaries;
        for (var i = merged.Count - 1; i >= 0; i--)
        {
            var existing = merged[i];
            var source = existing.Source?.OriginalString ?? string.Empty;
            if (existing.Contains(SkinDictionaryTagKey) ||
                source.Contains("Themes/Skin", StringComparison.OrdinalIgnoreCase))
            {
                merged.RemoveAt(i);
            }
        }

        var dict = new ResourceDictionary
        {
            Source = new Uri(skin.ResourceUri, UriKind.Absolute)
        };
        dict[SkinDictionaryTagKey] = true;
        merged.Add(dict);

        return skin;
    }
}
