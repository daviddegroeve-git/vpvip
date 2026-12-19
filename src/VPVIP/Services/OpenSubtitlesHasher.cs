using System.Buffers.Binary;
using System.IO;

namespace VPVIP.Services;

public static class OpenSubtitlesHasher
{
    private const int ChunkSize = 65536; // 64 KB

    public static string ComputeHash(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanSeek || !stream.CanRead)
            throw new ArgumentException("Stream must be readable and seekable.", nameof(stream));

        long streamSize = stream.Length;
        if (streamSize < ChunkSize)
            throw new ArgumentException($"File must be at least {ChunkSize} bytes to compute an OpenSubtitles hash.", nameof(stream));

        ulong hash = (ulong)streamSize;
        var buffer = new byte[ChunkSize];

        stream.Position = 0;
        ReadExact(stream, buffer);
        hash += SumLittleEndianUInt64(buffer);

        stream.Position = streamSize - ChunkSize;
        ReadExact(stream, buffer);
        hash += SumLittleEndianUInt64(buffer);

        return hash.ToString("x16");
    }

    public static Task<(string HashHex, long FileSize)> ComputeHashAsync(
        string filePath,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite,
                bufferSize: ChunkSize);
            var hash = ComputeHash(stream);
            return (hash, stream.Length);
        }, ct);
    }

    private static void ReadExact(Stream stream, byte[] buffer)
    {
        int totalRead = 0;
        while (totalRead < buffer.Length)
        {
            int read = stream.Read(buffer, totalRead, buffer.Length - totalRead);
            if (read == 0)
                throw new EndOfStreamException("Unexpected end of stream while reading hash chunk.");
            totalRead += read;
        }
    }

    private static ulong SumLittleEndianUInt64(ReadOnlySpan<byte> buffer)
    {
        ulong sum = 0;
        for (int i = 0; i <= buffer.Length - 8; i += 8)
            sum += BinaryPrimitives.ReadUInt64LittleEndian(buffer.Slice(i, 8));
        return sum;
    }
}
