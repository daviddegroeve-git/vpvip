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
}
