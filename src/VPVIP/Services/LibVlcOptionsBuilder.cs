using VPVIP.Models;

namespace VPVIP.Services;

public static class LibVlcOptionsBuilder
{
    public static string[] Build(AppSettings settings)
    {
        if (!settings.SubtitlesBackground)
            return ["--no-video-title-show"];

        return
        [
            "--no-video-title-show",
            "--freetype-background-opacity=190",
            "--freetype-background-color=0"
        ];
    }
}
