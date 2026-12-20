using System.IO;
using System.Text.RegularExpressions;
using VPVIP.Models;

namespace VPVIP.Services;

public static partial class MediaFilenameParser
{
    [GeneratedRegex(@"(?:^|[\s._\-\(\[])(?<s>\d{1,2})x(?<e>\d{1,3})(?=$|[\s._\-\)\]])|(?:^|[\s._\-\(\[])S(?<s>\d{1,2})\.?E(?<e>\d{1,3})(?=$|[\s._\-\)\]])", RegexOptions.IgnoreCase | RegexOptions.ECMAScript)]
    private static partial Regex EpisodeRegex();

    [GeneratedRegex(@"(?:^|[\s._\-\(\[])(?<year>(?:19|20)\d{2})(?=$|[\s._\-\)\]])", RegexOptions.ECMAScript)]
    private static partial Regex YearRegex();

    [GeneratedRegex(@"\[[^\]]*\]|\([^\)]*\)")]
    private static partial Regex BracketRegex();

    [GeneratedRegex(@"[\s._\-]+")]
    private static partial Regex SeparatorRegex();

    [GeneratedRegex(@"(?:^|\s)(?:2160p|1080p|720p|480p|4k|uhd|hdr|hdr10|dv|bluray|blu[\s._\-]?ray|bdrip|brrip|web[\s._\-]?dl|webrip|web|hdrip|dvdrip|hdtv|remux|x264|x265|h\.?264|h\.?265|hevc|avc|aac|ac3|eac3|dts|atmos|truehd|10bit|8bit)(?=$|\s)", RegexOptions.IgnoreCase | RegexOptions.ECMAScript)]
    private static partial Regex ReleaseTagRegex();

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
            var prefix = name[..episodeMatch.Index];
            var (title, year) = ExtractTitleAndYear(prefix);
            return new ParsedMediaInfo(title, year, season, episode, true);
        }

        var (movieTitle, movieYear) = ExtractTitleAndYear(name);
        return new ParsedMediaInfo(movieTitle, movieYear, null, null, false);
    }

    private static (string Title, int? Year) ExtractTitleAndYear(string input)
    {
        var matches = YearRegex().Matches(input);
        for (int i = matches.Count - 1; i >= 0; i--)
        {
            var match = matches[i];
            var candidateTitle = CleanTitle(input[..match.Index]);
            if (!string.IsNullOrWhiteSpace(candidateTitle))
            {
                var year = int.Parse(match.Groups["year"].Value);
                return (candidateTitle, year);
            }
        }

        return (CleanTitle(input), null);
    }

    private static string CleanTitle(string raw)
    {
        var noBrackets = BracketRegex().Replace(raw, " ");
        var normalized = SeparatorRegex().Replace(noBrackets, " ").Trim();
        var tagMatch = ReleaseTagRegex().Match(normalized);
        if (tagMatch.Success && tagMatch.Index > 0)
            normalized = normalized[..tagMatch.Index].Trim();
        return normalized;
    }
}
