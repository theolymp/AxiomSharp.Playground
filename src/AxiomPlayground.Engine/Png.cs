using System.Buffers.Binary;
using System.IO.Compression;

namespace AxiomPlayground.Engine;

/// <summary>
/// A small PNG writer for indexed pictures: one byte per pixel and a palette of up to 256 colours. The pixel data are
/// compressed once; several palettes (a light and a dark one) can share them.
/// </summary>
internal static class Png
{
    /// <summary>The compressed pixel data of <paramref name="pixels"/> (rows from the top, one palette index each).</summary>
    public static byte[] Compress(ReadOnlySpan<byte> pixels, int width, int height)
    {
        using var buffer = new MemoryStream();
        using (var zlib = new ZLibStream(buffer, CompressionLevel.Optimal, leaveOpen: true))
        {
            var row = new byte[width + 1];
            for (int y = 0; y < height; y++)
            {
                // filter "none": neighbouring palette indices compress well as they are
                pixels.Slice(y * width, width).CopyTo(row.AsSpan(1));
                zlib.Write(row);
            }
        }
        return buffer.ToArray();
    }

    /// <summary>A complete file as a data URI; <paramref name="palette"/> holds red, green and blue of every colour.</summary>
    public static string DataUri(byte[] compressed, int width, int height, byte[] palette)
    {
        using var file = new MemoryStream();
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8; // bits per index
        header[9] = 3; // indexed colour
        header[10] = header[11] = header[12] = 0;
        Chunk(file, "IHDR"u8, header);
        Chunk(file, "PLTE"u8, palette);
        Chunk(file, "IDAT"u8, compressed);
        Chunk(file, "IEND"u8, []);
        return "data:image/png;base64," + Convert.ToBase64String(file.GetBuffer(), 0, (int)file.Length);
    }

    private static void Chunk(Stream file, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        file.Write(number);
        file.Write(type);
        file.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, ~Crc(Crc(uint.MaxValue, type), data));
        file.Write(number);
    }

    private static readonly uint[] Table = [.. Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        return c;
    })];

    private static uint Crc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte b in data) crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc;
    }
}
