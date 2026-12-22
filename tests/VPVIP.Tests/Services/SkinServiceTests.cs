using System.IO;
using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class SkinServiceTests
{
    [Fact]
    public void Catalog_ContainsThreeDistinctSkins()
    {
        Assert.Equal(3, SkinService.Catalog.Count);
        Assert.Contains(SkinService.Catalog, s => s.Id == "obsidian-spatial");
        Assert.Contains(SkinService.Catalog, s => s.Id == "aether-editorial");
        Assert.Contains(SkinService.Catalog, s => s.Id == "kinetic-hud");
    }

    [Theory]
    [InlineData(null, "obsidian-spatial")]
    [InlineData("", "obsidian-spatial")]
    [InlineData("unknown-skin", "obsidian-spatial")]
    [InlineData("AETHER-EDITORIAL", "aether-editorial")]
    [InlineData("  kinetic-hud  ", "kinetic-hud")]
    public void NormalizeSkinId_HandlesInvalidAndCaseInsensitiveInputs(string? input, string expected)
    {
        Assert.Equal(expected, SkinService.NormalizeSkinId(input));
    }

    [Fact]
    public async Task SettingsService_RoundTripsSkinPreference()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vpvip_skin_{Guid.NewGuid()}.json");
        try
        {
            var svc = new SettingsService(path);
            await svc.SaveAsync(new AppSettings { Skin = "kinetic-hud" });

            var loaded = await svc.LoadAsync();
            Assert.Equal("kinetic-hud", loaded.Skin);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
