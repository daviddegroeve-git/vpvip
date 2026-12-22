using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class PlaybackTimeFormatterTests
{
    [Theory]
    [InlineData(0, "00:00:00")]
    [InlineData(-500, "00:00:00")]
    [InlineData(401_000, "00:06:41")]
    [InlineData(4_860_000, "01:21:00")]
    public void FormatTime_FormatsMilliseconds(long ms, string expected)
    {
        Assert.Equal(expected, PlaybackTimeFormatter.FormatTime(ms));
    }

    [Fact]
    public void FormatPrimaryTime_ReturnsElapsed_WhenShowRemainingIsFalse()
    {
        Assert.Equal("00:06:41", PlaybackTimeFormatter.FormatPrimaryTime(401_000, 4_860_000, showRemaining: false));
    }

    [Fact]
    public void FormatPrimaryTime_ReturnsNegativeRemaining_WhenShowRemainingIsTrue()
    {
        Assert.Equal("-01:14:19", PlaybackTimeFormatter.FormatPrimaryTime(401_000, 4_860_000, showRemaining: true));
    }

    [Fact]
    public void FormatPrimaryTime_FallsBackToElapsed_WhenLengthIsZeroOrNegative()
    {
        Assert.Equal("00:06:41", PlaybackTimeFormatter.FormatPrimaryTime(401_000, 0, showRemaining: true));
        Assert.Equal("00:00:00", PlaybackTimeFormatter.FormatPrimaryTime(-1, -1, showRemaining: true));
    }

    [Fact]
    public void FormatPrimaryTime_ClampsRemainingToZero_WhenTimeExceedsLength()
    {
        Assert.Equal("-00:00:00", PlaybackTimeFormatter.FormatPrimaryTime(5_000_000, 4_860_000, showRemaining: true));
    }
}
