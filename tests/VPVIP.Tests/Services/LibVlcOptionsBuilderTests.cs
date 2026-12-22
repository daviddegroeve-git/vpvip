using VPVIP.Models;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public sealed class LibVlcOptionsBuilderTests
{
    [Fact]
    public void Build_DefaultSettings_ExcludesFreetypeBackgroundFlags()
    {
        var options = LibVlcOptionsBuilder.Build(new AppSettings());

        Assert.Contains("--no-video-title-show", options);
        Assert.DoesNotContain(options, o => o.StartsWith("--freetype-background-", StringComparison.Ordinal));
    }

    [Fact]
    public void Build_SubtitlesBackgroundEnabled_IncludesFreetypeBackgroundFlags()
    {
        var options = LibVlcOptionsBuilder.Build(new AppSettings { SubtitlesBackground = true });

        Assert.Contains("--no-video-title-show", options);
        Assert.Contains("--freetype-background-opacity=190", options);
        Assert.Contains("--freetype-background-color=0", options);
    }
}
