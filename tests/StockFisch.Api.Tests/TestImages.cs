using System.Buffers.Binary;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace StockFisch.Api.Tests;

/// <summary>Images made in memory for the tests.</summary>
public static class TestImages
{
    public static byte[] Png(int width, int height) => Encode(Plain(width, height), new PngEncoder());
    public static byte[] Jpeg(int width, int height) => Encode(Plain(width, height), new JpegEncoder());
    public static byte[] Webp(int width, int height) => Encode(Plain(width, height), new WebpEncoder());
    public static byte[] Gif(int width, int height) => Encode(Plain(width, height), new GifEncoder());
    public static byte[] Bmp(int width, int height) => Encode(Plain(width, height), new BmpEncoder());

    /// <summary>A PNG of random pixels, which hardly compresses: about width x height x 4 bytes.</summary>
    public static byte[] NoisyPng(int width, int height, int seed = 1)
    {
        var random = new Random(seed);
        using var image = new Image<Rgba32>(width, height);
        image.ProcessPixelRows(rows =>
        {
            for (var y = 0; y < rows.Height; y++)
            {
                var row = rows.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    row[x] = new Rgba32((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), 255);
                }
            }
        });
        return Encode(image, new PngEncoder());
    }

    /// <summary>
    /// Pads a PNG to exactly <paramref name="length"/> bytes with a tEXt chunk placed before IEND,
    /// so it is still a valid PNG.
    /// </summary>
    public static byte[] PadPng(byte[] png, int length)
    {
        const int iendLength = 12;
        const int chunkOverhead = 12; // length, type, CRC
        var keyword = Encoding.ASCII.GetBytes("Comment\0");
        var textLength = length - png.Length - chunkOverhead - keyword.Length;
        if (textLength < 0) throw new ArgumentException("The PNG is already too long.");

        var data = new byte[keyword.Length + textLength];
        keyword.CopyTo(data, 0);
        data.AsSpan(keyword.Length).Fill((byte)'x');

        var chunk = new byte[chunkOverhead + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
        Encoding.ASCII.GetBytes("tEXt").CopyTo(chunk, 4);
        data.CopyTo(chunk, 8);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + data.Length), Crc32(chunk.AsSpan(4, 4 + data.Length)));

        var result = new byte[length];
        var head = png.Length - iendLength;
        png.AsSpan(0, head).CopyTo(result);
        chunk.CopyTo(result, head);
        png.AsSpan(head).CopyTo(result.AsSpan(head + chunk.Length));
        return result;
    }

    private static Image<Rgba32> Plain(int width, int height)
    {
        var image = new Image<Rgba32>(width, height);
        image.ProcessPixelRows(rows =>
        {
            for (var y = 0; y < rows.Height; y++)
            {
                var row = rows.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++) row[x] = new Rgba32((byte)(x * 7), (byte)(y * 5), 128, 255);
            }
        });
        return image;
    }

    private static byte[] Encode(Image image, IImageEncoder encoder)
    {
        using (image)
        {
            using var stream = new MemoryStream();
            image.Save(stream, encoder);
            return stream.ToArray();
        }
    }

    private static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return crc ^ 0xFFFFFFFFu;
    }
}

public static class MoreTestImages
{
    public static byte[] Encode(int width, int height, SixLabors.ImageSharp.Formats.IImageEncoder encoder, ushort? orientation = null, bool noisy = false)
    {
        using var image = Image.Load(noisy ? TestImages.NoisyPng(width, height) : TestImages.Png(width, height));
        if (orientation is { } o)
        {
            image.Metadata.ExifProfile = new SixLabors.ImageSharp.Metadata.Profiles.Exif.ExifProfile();
            image.Metadata.ExifProfile.SetValue(SixLabors.ImageSharp.Metadata.Profiles.Exif.ExifTag.Orientation, o);
        }
        using var stream = new MemoryStream();
        image.Save(stream, encoder);
        return stream.ToArray();
    }
}
