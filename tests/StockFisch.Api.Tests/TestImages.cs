using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using SkiaSharp;

namespace StockFisch.Api.Tests;

/// <summary>Images made in memory for the tests.</summary>
public static class TestImages
{
    public static byte[] Png(int width, int height) => Encode(width, height, SKEncodedImageFormat.Png, 100);
    public static byte[] Jpeg(int width, int height) => Encode(width, height, SKEncodedImageFormat.Jpeg, 90);
    public static byte[] Webp(int width, int height) => Encode(width, height, SKEncodedImageFormat.Webp, 80);

    /// <summary>A lossless WebP (a VP8L chunk).</summary>
    public static byte[] LosslessWebp(int width, int height)
    {
        using var bitmap = Draw(width, height, noisy: false, seed: 1);
        using var pixmap = bitmap.PeekPixels();
        using var data = pixmap.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossless, 100));
        return data!.ToArray();
    }

    /// <summary>A PNG of random pixels, which hardly compresses: about width x height x 4 bytes.</summary>
    public static byte[] NoisyPng(int width, int height, int seed = 1) => Encode(width, height, SKEncodedImageFormat.Png, 100, noisy: true, seed);

    /// <summary>An image of the plain test pattern (or random pixels) encoded with SkiaSharp.</summary>
    public static byte[] Encode(int width, int height, SKEncodedImageFormat format, int quality, bool noisy = false, int seed = 1)
    {
        using var bitmap = Draw(width, height, noisy, seed);
        using var pixmap = bitmap.PeekPixels();
        using var data = format == SKEncodedImageFormat.Webp
            ? pixmap.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, quality))
            : pixmap.Encode(format, quality);
        return data!.ToArray();
    }

    private static SKBitmap Draw(int width, int height, bool noisy, int seed)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        var rowBytes = bitmap.RowBytes;
        var pixels = new byte[rowBytes * height];
        var random = new Random(seed);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = y * rowBytes + x * 4;
                if (noisy)
                {
                    pixels[i] = (byte)random.Next(256);
                    pixels[i + 1] = (byte)random.Next(256);
                    pixels[i + 2] = (byte)random.Next(256);
                }
                else
                {
                    pixels[i] = (byte)(x * 7);
                    pixels[i + 1] = (byte)(y * 5);
                    pixels[i + 2] = 128;
                }
                pixels[i + 3] = 255;
            }
        }
        Marshal.Copy(pixels, 0, bitmap.GetPixels(), pixels.Length);
        bitmap.NotifyPixelsChanged();
        return bitmap;
    }

    /// <summary>The format and stored size of an image, read by SkiaSharp; null format when it can't be read.</summary>
    public static (SKEncodedImageFormat? Format, int Width, int Height) Identify(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null) return (null, 0, 0);
        return (codec.EncodedFormat, codec.Info.Width, codec.Info.Height);
    }

    /// <summary>The colour of one pixel of the first frame, as decoded by SkiaSharp.</summary>
    public static SKColor PixelAt(byte[] bytes, int x, int y)
    {
        using var bitmap = SKBitmap.Decode(bytes);
        return bitmap.GetPixel(x, y);
    }

    // GIF and BMP, written by hand so they are complete files of their format.

    /// <summary>A GIF89a with a 4-colour global palette and one image, LZW codes written uncompressed.</summary>
    public static byte[] Gif(int width, int height)
    {
        using var output = new MemoryStream();
        output.Write("GIF89a"u8);
        WriteUInt16Le(output, width);
        WriteUInt16Le(output, height);
        output.WriteByte(0xF1); // global colour table, 8-bit colour resolution, 4 entries
        output.WriteByte(0); // background colour
        output.WriteByte(0); // aspect ratio
        output.Write([0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255]);

        output.WriteByte(0x2C); // image descriptor
        WriteUInt16Le(output, 0);
        WriteUInt16Le(output, 0);
        WriteUInt16Le(output, width);
        WriteUInt16Le(output, height);
        output.WriteByte(0); // no local colour table, not interlaced

        const int minCodeSize = 2;
        const int clear = 1 << minCodeSize, end = clear + 1, codeSize = minCodeSize + 1;
        output.WriteByte(minCodeSize);
        var bits = new BitWriter();
        bits.Write(clear, codeSize);
        var sinceClear = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                // A clear code every two pixels keeps the code size at three bits.
                if (sinceClear == 2) { bits.Write(clear, codeSize); sinceClear = 0; }
                bits.Write((x + y) % 4, codeSize);
                sinceClear++;
            }
        }
        bits.Write(end, codeSize);
        var data = bits.ToArray();
        for (var i = 0; i < data.Length; i += 255)
        {
            var n = Math.Min(255, data.Length - i);
            output.WriteByte((byte)n);
            output.Write(data, i, n);
        }
        output.WriteByte(0); // block terminator
        output.WriteByte(0x3B); // trailer
        return output.ToArray();
    }

    /// <summary>A 24-bit bottom-up BMP with a 54-byte header.</summary>
    public static byte[] Bmp(int width, int height)
    {
        var rowBytes = (width * 3 + 3) & ~3;
        var imageSize = rowBytes * height;
        var file = new byte[54 + imageSize];
        file[0] = (byte)'B';
        file[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), file.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), 54);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(18), width);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(22), height);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(26), 1);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(28), 24);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(34), imageSize);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(38), 2835);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(42), 2835);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = 54 + (height - 1 - y) * rowBytes + x * 3;
                file[i] = 128;
                file[i + 1] = (byte)(y * 5);
                file[i + 2] = (byte)(x * 7);
            }
        }
        return file;
    }

    // Orientation marks.

    /// <summary>An EXIF block: a little-endian TIFF header and IFD0 with only the orientation tag.</summary>
    public static byte[] ExifBlock(ushort orientation)
    {
        var block = new byte[8 + 2 + 12 + 4];
        block[0] = (byte)'I';
        block[1] = (byte)'I';
        BinaryPrimitives.WriteUInt16LittleEndian(block.AsSpan(2), 42);
        BinaryPrimitives.WriteUInt32LittleEndian(block.AsSpan(4), 8);
        BinaryPrimitives.WriteUInt16LittleEndian(block.AsSpan(8), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(block.AsSpan(10), 0x0112);
        BinaryPrimitives.WriteUInt16LittleEndian(block.AsSpan(12), 3); // SHORT
        BinaryPrimitives.WriteUInt32LittleEndian(block.AsSpan(14), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(block.AsSpan(18), orientation);
        // Next IFD offset (0) is already zero.
        return block;
    }

    /// <summary>The JPEG with an APP1 Exif segment holding the orientation inserted right after SOI.</summary>
    public static byte[] WithJpegOrientation(byte[] jpeg, ushort orientation)
    {
        var exif = ExifBlock(orientation);
        var segment = new byte[4 + 6 + exif.Length];
        segment[0] = 0xFF;
        segment[1] = 0xE1;
        BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), (ushort)(2 + 6 + exif.Length));
        "Exif\0\0"u8.CopyTo(segment.AsSpan(4));
        exif.CopyTo(segment, 10);
        return [.. jpeg.AsSpan(0, 2), .. segment, .. jpeg.AsSpan(2)];
    }

    /// <summary>The PNG with an eXIf chunk holding the orientation right after IHDR.</summary>
    public static byte[] WithPngOrientation(byte[] png, ushort orientation)
    {
        const int afterIhdr = 8 + 25;
        return [.. png.AsSpan(0, afterIhdr), .. PngChunk("eXIf", ExifBlock(orientation)), .. png.AsSpan(afterIhdr)];
    }

    /// <summary>The WebP rebuilt as VP8X (EXIF flag set), its image chunk, then an EXIF chunk with the orientation.</summary>
    public static byte[] WithWebpOrientation(byte[] webp, ushort orientation)
    {
        var (_, width, height) = Identify(webp);
        var image = webp.AsSpan(12, (int)BinaryPrimitives.ReadUInt32LittleEndian(webp.AsSpan(4)) - 4).ToArray();

        var vp8x = new byte[10];
        vp8x[0] = 0x08; // EXIF
        WriteUInt24Le(vp8x.AsSpan(4), width - 1);
        WriteUInt24Le(vp8x.AsSpan(7), height - 1);

        using var body = new MemoryStream();
        body.Write("WEBP"u8);
        WriteRiffChunk(body, "VP8X", vp8x);
        body.Write(image);
        WriteRiffChunk(body, "EXIF", ExifBlock(orientation));
        var content = body.ToArray();

        var file = new byte[8 + content.Length];
        "RIFF"u8.CopyTo(file);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(4), (uint)content.Length);
        content.CopyTo(file, 8);
        return file;
    }

    // Damaged, cut and padded files.

    /// <summary>The PNG without its IEND chunk.</summary>
    public static byte[] PngWithoutIend(byte[] png) => png[..^12];

    /// <summary>The PNG with one byte of its first IDAT chunk's CRC flipped.</summary>
    public static byte[] PngWithBadIdatCrc(byte[] png)
    {
        var copy = (byte[])png.Clone();
        var i = 8;
        while (i + 8 <= copy.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(copy.AsSpan(i));
            if (Encoding.ASCII.GetString(copy, i + 4, 4) == "IDAT")
            {
                copy[i + 8 + length] ^= 0xFF;
                return copy;
            }
            i += 12 + length;
        }
        throw new ArgumentException("The PNG has no IDAT chunk.");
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
        var chunk = PngChunk("tEXt", data);

        var result = new byte[length];
        var head = png.Length - iendLength;
        png.AsSpan(0, head).CopyTo(result);
        chunk.CopyTo(result, head);
        png.AsSpan(head).CopyTo(result.AsSpan(head + chunk.Length));
        return result;
    }

    /// <summary>The file followed by <paramref name="count"/> bytes of a fixed non-zero pattern, as a motion photo's video.</summary>
    public static byte[] WithTrailingBytes(byte[] file, int count)
    {
        var result = new byte[file.Length + count];
        file.CopyTo(result, 0);
        for (var i = 0; i < count; i++) result[file.Length + i] = (byte)(i * 31 % 251 + 1);
        return result;
    }

    /// <summary>An animated PNG of two frames: red, then blue.</summary>
    public static byte[] AnimatedPng(int width, int height)
    {
        using var output = new MemoryStream();
        output.Write(PngSignature);
        output.Write(PngChunk("IHDR", Ihdr(width, height, 2, 8)));

        var actl = new byte[8];
        BinaryPrimitives.WriteUInt32BigEndian(actl, 2);
        output.Write(PngChunk("acTL", actl));

        output.Write(PngChunk("fcTL", Fctl(0, width, height)));
        output.Write(PngChunk("IDAT", SolidRgbData(width, height, 255, 0, 0)));

        output.Write(PngChunk("fcTL", Fctl(1, width, height)));
        var frame = SolidRgbData(width, height, 0, 0, 255);
        var fdat = new byte[4 + frame.Length];
        BinaryPrimitives.WriteUInt32BigEndian(fdat, 2);
        frame.CopyTo(fdat, 4);
        output.Write(PngChunk("fdAT", fdat));

        output.Write(PngChunk("IEND", []));
        return output.ToArray();
    }

    /// <summary>The animated PNG cut off in its second frame: half of its fdAT chunk and IEND are missing.</summary>
    public static byte[] AnimatedPngCut(int width, int height)
    {
        var png = AnimatedPng(width, height);
        var fdatStart = IndexOfChunk(png, "fdAT");
        var fdatLength = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(fdatStart));
        return png[..(fdatStart + 8 + fdatLength / 2)];
    }

    /// <summary>
    /// A PNG written by hand in any colour type (0, 2, 3, 4, 6) and bit depth the standard allows, filter 0 on every row.
    /// </summary>
    public static byte[] HandPng(int width, int height, int colourType, int bitDepth)
    {
        var samples = colourType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => throw new ArgumentOutOfRangeException(nameof(colourType)) };
        var max = (1 << bitDepth) - 1;
        var rowBytes = (width * samples * bitDepth + 7) / 8;
        var raw = new byte[(rowBytes + 1) * height];
        for (var y = 0; y < height; y++)
        {
            var row = raw.AsSpan(y * (rowBytes + 1) + 1, rowBytes);
            var bit = 0;
            for (var x = 0; x < width; x++)
            {
                for (var s = 0; s < samples; s++)
                {
                    var value = (x * 3 + y * 5 + s * 7) & max;
                    if (bitDepth == 16)
                    {
                        BinaryPrimitives.WriteUInt16BigEndian(row[(bit / 8)..], (ushort)(value * 257 % 65536));
                    }
                    else if (bitDepth == 8)
                    {
                        row[bit / 8] = (byte)value;
                    }
                    else
                    {
                        row[bit / 8] |= (byte)(value << (8 - bitDepth - bit % 8));
                    }
                    bit += bitDepth;
                }
            }
        }

        using var output = new MemoryStream();
        output.Write(PngSignature);
        output.Write(PngChunk("IHDR", Ihdr(width, height, colourType, bitDepth)));
        if (colourType == 3)
        {
            var palette = new byte[(max + 1) * 3];
            for (var i = 0; i <= max; i++)
            {
                palette[i * 3] = (byte)(i * 37);
                palette[i * 3 + 1] = (byte)(i * 91);
                palette[i * 3 + 2] = (byte)(255 - i);
            }
            output.Write(PngChunk("PLTE", palette));
        }
        output.Write(PngChunk("IDAT", Compress(raw)));
        output.Write(PngChunk("IEND", []));
        return output.ToArray();
    }

    /// <summary>The JPEG with its SOF0 marker byte and precision byte overwritten.</summary>
    public static byte[] JpegWithSof(byte[] jpeg, byte sofMarker, byte precision)
    {
        var copy = (byte[])jpeg.Clone();
        var i = 2;
        while (i + 4 < copy.Length)
        {
            if (copy[i] != 0xFF) throw new ArgumentException("Not a marker.");
            var marker = copy[i + 1];
            if (marker == 0xC0)
            {
                copy[i + 1] = sofMarker;
                copy[i + 4] = precision;
                return copy;
            }
            i += 2 + ((copy[i + 2] << 8) | copy[i + 3]);
        }
        throw new ArgumentException("The JPEG has no SOF0 marker.");
    }

    /// <summary>The PNG with the width and height in its IHDR chunk changed (CRC kept right).</summary>
    public static byte[] WithIhdrSize(byte[] png, int width, int height)
    {
        var ihdr = png.AsSpan(16, 13).ToArray();
        BinaryPrimitives.WriteInt32BigEndian(ihdr, width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        return [.. png.AsSpan(0, 8), .. PngChunk("IHDR", ihdr), .. png.AsSpan(33)];
    }

    /// <summary>The offset of the first PNG chunk of this type (its length field).</summary>
    public static int IndexOfChunk(byte[] png, string type)
    {
        var i = 8;
        while (i + 8 <= png.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(i));
            if (Encoding.ASCII.GetString(png, i + 4, 4) == type) return i;
            i += 12 + length;
        }
        return -1;
    }

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static byte[] Ihdr(int width, int height, int colourType, int bitDepth)
    {
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = (byte)bitDepth;
        ihdr[9] = (byte)colourType;
        return ihdr;
    }

    private static byte[] Fctl(uint sequence, int width, int height)
    {
        var fctl = new byte[26];
        BinaryPrimitives.WriteUInt32BigEndian(fctl, sequence);
        BinaryPrimitives.WriteInt32BigEndian(fctl.AsSpan(4), width);
        BinaryPrimitives.WriteInt32BigEndian(fctl.AsSpan(8), height);
        BinaryPrimitives.WriteUInt16BigEndian(fctl.AsSpan(20), 1);
        BinaryPrimitives.WriteUInt16BigEndian(fctl.AsSpan(22), 10);
        return fctl;
    }

    private static byte[] SolidRgbData(int width, int height, byte r, byte g, byte b)
    {
        var rowBytes = width * 3 + 1;
        var raw = new byte[rowBytes * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = y * rowBytes + 1 + x * 3;
                raw[i] = r;
                raw[i + 1] = g;
                raw[i + 2] = b;
            }
        }
        return Compress(raw);
    }

    private static byte[] Compress(byte[] raw)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true)) zlib.Write(raw);
        return output.ToArray();
    }

    /// <summary>A PNG chunk: length, type, data and CRC.</summary>
    public static byte[] PngChunk(string type, byte[] data)
    {
        var chunk = new byte[12 + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(chunk, 4);
        data.CopyTo(chunk, 8);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + data.Length), Crc32(chunk.AsSpan(4, 4 + data.Length)));
        return chunk;
    }

    private static void WriteRiffChunk(Stream output, string type, byte[] data)
    {
        output.Write(Encoding.ASCII.GetBytes(type));
        Span<byte> size = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(size, (uint)data.Length);
        output.Write(size);
        output.Write(data);
        if ((data.Length & 1) != 0) output.WriteByte(0);
    }

    private static void WriteUInt16Le(Stream output, int value)
    {
        output.WriteByte((byte)value);
        output.WriteByte((byte)(value >> 8));
    }

    private static void WriteUInt24Le(Span<byte> target, int value)
    {
        target[0] = (byte)value;
        target[1] = (byte)(value >> 8);
        target[2] = (byte)(value >> 16);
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

    /// <summary>Packs codes least significant bit first, as GIF's LZW data is.</summary>
    private sealed class BitWriter
    {
        private readonly List<byte> bytes = [];
        private int current;
        private int used;

        public void Write(int code, int size)
        {
            for (var k = 0; k < size; k++)
            {
                current |= ((code >> k) & 1) << used;
                if (++used == 8)
                {
                    bytes.Add((byte)current);
                    current = 0;
                    used = 0;
                }
            }
        }

        public byte[] ToArray()
        {
            if (used > 0)
            {
                bytes.Add((byte)current);
                current = 0;
                used = 0;
            }
            return [.. bytes];
        }
    }
}
