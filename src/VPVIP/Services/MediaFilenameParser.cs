using System.IO;
using System.Text.RegularExpressions;
using VPVIP.Models;

namespace VPVIP.Services;

public static partial class MediaFilenameParser
{
    [GeneratedRegex(@"(?:^|[\s._\-\(\[])(?<s>\d{1,2})x(?<e>\d{1,2})(?:$|[\s._\-\)\]])|S(?<s>\d{1,2})\s*E(?<e>\d{1,2})", RegexOptions.IgnoreCase)]
    private static partial Regex EpisodeRegex();

    [GeneratedRegex(@"(?:^|[\s._\-\(\[])(?<year>(?:19|20)\d{2})(?:$|[\s._\-\)\]])")]
    private static partial Regex YearRegex();

    [GeneratedRegex(@"\[[^\]]*\]|\([^\)]*\)")]
    private static partial Regex BracketRegex();

    [GeneratedRegex(@"[\s._\-]+")]
    private static partial Regex SeparatorRegex();

    public static ParsedMediaInfo Parse(string filePathOrName)
    {
        var name = Path.GetFileNameWithoutExtension(filePathOrName);
        if (string.IsNullOrWhiteSpace(name))
            return new ParsedMediaInfo(string.Empty, null, null, null, false);

        var episodeMatch = EpisodeRegex().Match(name);
        if (episodeMatch.Success)
        {
            var season = int.Parse(episodeMatch.Groups["s"].Value);
            var episode = int.Parse(episodeMatch.Groups["e"].Value);
            var rawTitle = name[..episodeMatch.Index];
            var title = CleanTitle(rawTitle);
            return new ParsedMediaInfo(title, null, season, episode, true);
        }

        var yearMatch = YearRegex().Match(name);
        if (yearMatch.Success)
        {
            var year = int.Parse(yearMatch.Groups["year"].Value);
            var rawTitle = name[..yearMatch.Index];
            var title = CleanTitle(rawTitle);
            return new ParsedMediaInfo(title, year, null, null, false);
        }

        return new ParsedMediaInfo(CleanTitle(name), null, null, null, false);
    }

    private static string CleanTitle(string raw)
    {
        var noBrackets = BracketRegex().Replace(raw, " ");
        var normalized = SeparatorRegex().Replace(noBrackets, " ").Trim();
        return normalized;
    }
}
