using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class MediaFilenameParserTests
{
    [Fact]
    public void Parse_ExtractsMovieTitleAndYear_FromSceneFilename()
    {
        var result = MediaFilenameParser.Parse(@"C:\Movies\The.Matrix.1999.1080p.BluRay.x264-[YTS.MX].mkv");

        Assert.Equal("The Matrix", result.Title);
        Assert.Equal(1999, result.Year);
        Assert.False(result.IsEpisode);
        Assert.Null(result.Season);
        Assert.Null(result.Episode);
    }

    [Fact]
    public void Parse_ExtractsTvShowSeasonAndEpisode_FromSxxExxPattern()
    {
        var result = MediaFilenameParser.Parse(@"D:\Shows\Breaking.Bad.S02E05.720p.WEB-DL.mkv");

        Assert.Equal("Breaking Bad", result.Title);
        Assert.True(result.IsEpisode);
        Assert.Equal(2, result.Season);
        Assert.Equal(5, result.Episode);
    }

    [Fact]
    public void Parse_ExtractsTvShowSeasonAndEpisode_FromNxNNPattern()
    {
        var result = MediaFilenameParser.Parse("Attack on Titan - 1x12.mp4");

        Assert.Equal("Attack on Titan", result.Title);
        Assert.True(result.IsEpisode);
        Assert.Equal(1, result.Season);
        Assert.Equal(12, result.Episode);
    }

    [Fact]
    public void Parse_ExtractsMovieTitleAndYear_FromParenthesizedYear()
    {
        var result = MediaFilenameParser.Parse("My Video (2024).mp4");

        Assert.Equal("My Video", result.Title);
        Assert.Equal(2024, result.Year);
        Assert.False(result.IsEpisode);
    }

    [Fact]
    public void Parse_HandlesTitleWithoutYearOrEpisode()
    {
        var result = MediaFilenameParser.Parse("Home_Vacation_Clip.mp4");

        Assert.Equal("Home Vacation Clip", result.Title);
        Assert.Null(result.Year);
        Assert.False(result.IsEpisode);
    }

    [Fact]
    public void Parse_PreservesYearInTitle_WhenReleaseYearFollows()
    {
        var odyssey = MediaFilenameParser.Parse("2001.A.Space.Odyssey.1968.1080p.BluRay.mkv");
        Assert.Equal("2001 A Space Odyssey", odyssey.Title);
        Assert.Equal(1968, odyssey.Year);

        var war = MediaFilenameParser.Parse("1917.2019.1080p.mkv");
        Assert.Equal("1917", war.Title);
        Assert.Equal(2019, war.Year);
    }

    [Fact]
    public void Parse_DoesNotFalsePositiveEpisode_InsideWords()
    {
        var result = MediaFilenameParser.Parse("Phase2E1.mkv");
        Assert.False(result.IsEpisode);
        Assert.Equal("Phase2E1", result.Title);
    }

    [Fact]
    public void Parse_ExtractsYearAndEpisode_WhenBothPresent()
    {
        var result = MediaFilenameParser.Parse("Show.2022.S01E03.1080p.mkv");
        Assert.True(result.IsEpisode);
        Assert.Equal("Show", result.Title);
        Assert.Equal(2022, result.Year);
        Assert.Equal(1, result.Season);
        Assert.Equal(3, result.Episode);
    }

    [Fact]
    public void Parse_StripsReleaseTags_WhenNoYearIsPresent()
    {
        var result = MediaFilenameParser.Parse("Inception.1080p.BluRay.x264-GROUP.mkv");

        Assert.Equal("Inception", result.Title);
        Assert.Null(result.Year);
        Assert.False(result.IsEpisode);
    }
}
