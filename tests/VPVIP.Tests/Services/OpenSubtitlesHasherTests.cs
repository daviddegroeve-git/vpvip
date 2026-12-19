using System.IO;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class OpenSubtitlesHasherTests
{
    [Fact]
    public void ComputeHash_ThrowsArgumentException_WhenStreamSmallerThan64KB()
    {
        using var stream = new MemoryStream(new byte[1024]);
        Assert.Throws<ArgumentException>(() => OpenSubtitlesHasher.ComputeHash(stream));
    }

    [Fact]
    public void ComputeHash_ComputesDeterministic16CharHex_ForZeroBuffer()
    {
        var size = 131072; // 128 KB
        using var stream = new MemoryStream(new byte[size]);

        var hash = OpenSubtitlesHasher.ComputeHash(stream);

        // With all zero bytes, hash == (ulong)size formatted as 16-char lowercase hex
        Assert.Equal(size.ToString("x16"), hash);
    }

    [Fact]
    public void ComputeHash_IncludesBothHeadAndTail64KBChunks()
    {
        var size = 200_000;
        var data = new byte[size];
        data[0] = 1;           // First 64KB chunk
        data[size - 8] = 2;    // Last 64KB chunk
        using var stream = new MemoryStream(data);

        var hash = OpenSubtitlesHasher.ComputeHash(stream);

        ulong expected = (ulong)size + 1UL + 2UL;
        Assert.Equal(expected.ToString("x16"), hash);
    }
}
