using System.Buffers.Binary;
using SkiaSharp;

namespace StockFisch.Api.Parts;

/// <summary>A photo that is kept for a part: its bytes, type, displayed size and list preview (PNG).</summary>
public sealed record KeptPhoto(byte[] Bytes, string ContentType, int Width, int Height, byte[] Thumbnail);

/// <summary>Either the photo errors, or the photo to keep.</summary>
public sealed record PhotoResult(IReadOnlyList<PartError> Errors, KeptPhoto? Photo)
{
    public bool IsAccepted => Photo is not null;
}

/// <summary>Checks a photo's type and size, shrinks a large photo in its own format, and makes the list preview.</summary>
public static class PhotoProcessor
{
    /// <summary>The largest photo accepted: 10 MB.</summary>
    public const int MaxUploadBytes = 10 * 1024 * 1024;

    /// <summary>A kept photo is at most this large; larger photos are shrunk.</summary>
    public const int MaxKeptBytes = 2 * 1024 * 1024;

    /// <summary>The list preview fits within this many pixels on each side.</summary>
    public const int ThumbnailSize = 128;

    /// <summary>How many bytes of an upload to hold: one more than the limit, to know it is over.</summary>
    public const int BytesToHold = MaxUploadBytes + 1;

    /// <summary>The most pixels (stored width x height) a photo may have.</summary>
    private const long MaxPixels = 100_000_000;

    private static readonly SKSamplingOptions Sampling = new(SKCubicResampler.Mitchell);

    /// <summary>
    /// Processes an uploaded photo.
    /// </summary>
    /// <param name="bytes">The upload, or at most its first <see cref="BytesToHold"/> bytes.</param>
    /// <param name="overLimit">Whether the whole upload was longer than <see cref="MaxUploadBytes"/>.</param>
    public static PhotoResult Process(ReadOnlyMemory<byte> bytes, bool overLimit)
    {
        overLimit |= bytes.Length > MaxUploadBytes;
        var format = DetectAcceptedFormat(bytes.Span);

        if (overLimit)
        {
            // Too large to decode: only the format is checked, from the first bytes.
            var errors = new List<PartError>();
            if (format is null) errors.Add(PartErrors.PhotoTypeError());
            errors.Add(PartErrors.PhotoTooLargeError());
            return new PhotoResult(errors, null);
        }

        if (format is null) return Refused();

        int end;
        var complete =
            format == Jpeg ? PhotoStructure.IsCompleteJpeg(bytes.Span, out end)
            : format == Png ? PhotoStructure.IsCompletePng(bytes.Span, out end)
            : PhotoStructure.IsCompleteWebp(bytes.Span, out end);
        if (!complete) return Refused();

        try
        {
            return Decode(bytes, end, format);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return Refused();
        }
    }

    private static PhotoResult Refused() => new([PartErrors.PhotoTypeError()], null);

    private sealed record AcceptedFormat(string ContentType, SKEncodedImageFormat Skia);

    private static readonly AcceptedFormat Jpeg = new("image/jpeg", SKEncodedImageFormat.Jpeg);
    private static readonly AcceptedFormat Png = new("image/png", SKEncodedImageFormat.Png);
    private static readonly AcceptedFormat Webp = new("image/webp", SKEncodedImageFormat.Webp);

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>The accepted format detected from the first bytes, or null when it is none of them.</summary>
    private static AcceptedFormat? DetectAcceptedFormat(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return Jpeg;
        if (b.StartsWith(PngSignature)) return Png;
        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return Webp;
        return null;
    }

    /// <summary>Decodes the first frame of the image up to its end, turns it upright, and makes the photo to keep.</summary>
    private static PhotoResult Decode(ReadOnlyMemory<byte> bytes, int end, AcceptedFormat format)
    {
        // Bytes after the image's end are never given to the decoder.
        using var data = SKData.CreateCopy(bytes.Span[..end]);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.EncodedFormat != format.Skia) return Refused();

        var width = codec.Info.Width;
        var height = codec.Info.Height;
        if (width <= 0 || height <= 0 || (long)width * height > MaxPixels) return Refused();

        var info = new SKImageInfo(width, height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
        using var decoded = new SKBitmap(info);
        var pixels = decoded.GetPixels();
        if (pixels == IntPtr.Zero) throw new InsufficientMemoryException("No memory for the photo's pixels.");
        if (codec.GetPixels(info, pixels, new SKCodecOptions(0)) != SKCodecResult.Success) return Refused();

        var orientation = ExifOrientation.Read(bytes.Span[..end], format == Jpeg ? ExifContainer.Jpeg : format == Png ? ExifContainer.Png : ExifContainer.Webp);
        using var turned = orientation == 1 ? null : TurnUpright(decoded, orientation);
        var upright = turned ?? decoded;

        var thumbnail = MakeThumbnail(upright);

        if (bytes.Length <= MaxKeptBytes)
        {
            return new PhotoResult([], new KeptPhoto(bytes.ToArray(), format.ContentType, upright.Width, upright.Height, thumbnail));
        }

        var (shrunk, keptWidth, keptHeight) = Shrink(upright, format, bytes.Length);
        return new PhotoResult([], new KeptPhoto(shrunk, format.ContentType, keptWidth, keptHeight, thumbnail));
    }

    /// <summary>Draws the bitmap through the transform for its EXIF orientation (2-8), mirroring included.</summary>
    private static SKBitmap TurnUpright(SKBitmap source, int orientation)
    {
        float w = source.Width, h = source.Height;
        var swap = orientation >= 5;
        var matrix = orientation switch
        {
            2 => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            3 => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            4 => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            5 => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            6 => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            7 => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            _ => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1), // 8
        };

        var info = source.Info.WithSize(swap ? source.Height : source.Width, swap ? source.Width : source.Height);
        var upright = new SKBitmap(info);
        if (upright.GetPixels() == IntPtr.Zero)
        {
            upright.Dispose();
            throw new InsufficientMemoryException("No memory for the upright photo.");
        }
        using var canvas = new SKCanvas(upright);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(source, 0, 0);
        canvas.Flush();
        return upright;
    }

    /// <summary>
    /// Resizes the upright original, keeping proportions, and re-encodes it in its own format until the result
    /// is at most <see cref="MaxKeptBytes"/>. Each round starts again from the original.
    /// </summary>
    private static (byte[] Bytes, int Width, int Height) Shrink(SKBitmap original, AcceptedFormat format, long originalLength)
    {
        double factor = 1;
        long lastSize = originalLength;
        while (true)
        {
            factor *= Math.Min(0.95, Math.Sqrt((double)MaxKeptBytes / lastSize));
            var width = Math.Max(1, (int)Math.Round(original.Width * factor));
            var height = Math.Max(1, (int)Math.Round(original.Height * factor));

            var output = EncodeResized(original, width, height, format.Skia);
            lastSize = output.Length;
            if (lastSize <= MaxKeptBytes) return (output, width, height);
            if (width == 1 && height == 1)
            {
                // Can't get any smaller; never happens in practice for the accepted formats.
                return (output, width, height);
            }
        }
    }

    /// <summary>A PNG preview that fits within 128 x 128, never enlarged; the smaller side is rounded half up.</summary>
    private static byte[] MakeThumbnail(SKBitmap upright)
    {
        var (width, height) = (upright.Width, upright.Height);
        if (width > ThumbnailSize || height > ThumbnailSize)
        {
            if (width >= height)
            {
                height = Math.Max(1, (int)Math.Round((double)height * ThumbnailSize / width, MidpointRounding.AwayFromZero));
                width = ThumbnailSize;
            }
            else
            {
                width = Math.Max(1, (int)Math.Round((double)width * ThumbnailSize / height, MidpointRounding.AwayFromZero));
                height = ThumbnailSize;
            }
        }
        return EncodeResized(upright, width, height, SKEncodedImageFormat.Png);
    }

    /// <summary>Encodes the bitmap, resized to the given size when it differs, as a single still image without metadata.</summary>
    private static byte[] EncodeResized(SKBitmap bitmap, int width, int height, SKEncodedImageFormat format)
    {
        using var resized = width == bitmap.Width && height == bitmap.Height ? null : bitmap.Resize(bitmap.Info.WithSize(width, height), Sampling);
        if (resized is null && (width != bitmap.Width || height != bitmap.Height)) throw new InsufficientMemoryException("No memory to resize the photo.");
        var target = resized ?? bitmap;

        using var pixmap = target.PeekPixels();
        using var encoded = format switch
        {
            SKEncodedImageFormat.Jpeg => pixmap.Encode(new SKJpegEncoderOptions(85, SKJpegEncoderDownsample.Downsample420, SKJpegEncoderAlphaOption.Ignore)),
            SKEncodedImageFormat.Webp => pixmap.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, 85)),
            _ => pixmap.Encode(SKPngEncoderOptions.Default),
        };
        if (encoded is null) throw new InvalidOperationException("The photo could not be encoded.");
        return encoded.ToArray();
    }
}

/// <summary>Where an EXIF block is stored in a file.</summary>
internal enum ExifContainer
{
    Jpeg,
    Png,
    Webp,
}

/// <summary>
/// Reads the EXIF orientation tag (0x0112) of a JPEG (APP1 Exif), PNG (eXIf) or WebP (EXIF chunk). Any problem means 1.
/// </summary>
internal static class ExifOrientation
{
    public static int Read(ReadOnlySpan<byte> image, ExifContainer container)
    {
        var block = container switch
        {
            ExifContainer.Jpeg => FindInJpeg(image),
            ExifContainer.Png => FindInPng(image),
            _ => FindInWebp(image),
        };
        return block.IsEmpty ? 1 : FromBlock(block);
    }

    private static ReadOnlySpan<byte> ExifPrefix => "Exif\0\0"u8;

    /// <summary>The TIFF block of the first APP1 segment starting "Exif\0\0", before the first scan.</summary>
    private static ReadOnlySpan<byte> FindInJpeg(ReadOnlySpan<byte> b)
    {
        var i = 2;
        while (i + 4 <= b.Length)
        {
            if (b[i] != 0xFF) return [];
            var marker = b[i + 1];
            if (marker == 0xFF) { i++; continue; }
            if (marker is 0xDA or 0xD9) return [];
            if (marker is 0x01 or (>= 0xD0 and <= 0xD7)) { i += 2; continue; }
            var length = (b[i + 2] << 8) | b[i + 3];
            if (length < 2 || i + 2 + length > b.Length) return [];
            var segment = b.Slice(i + 4, length - 2);
            if (marker == 0xE1 && segment.StartsWith(ExifPrefix)) return segment[ExifPrefix.Length..];
            i += 2 + length;
        }
        return [];
    }

    /// <summary>The data of the first eXIf chunk before IEND.</summary>
    private static ReadOnlySpan<byte> FindInPng(ReadOnlySpan<byte> b)
    {
        var i = 8;
        while (i + 12 <= b.Length)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(b[i..]);
            if (length > (uint)(b.Length - i - 12)) return [];
            var type = b.Slice(i + 4, 4);
            if (type.SequenceEqual("IEND"u8)) return [];
            if (type.SequenceEqual("eXIf"u8)) return b.Slice(i + 8, (int)length);
            i += 12 + (int)length;
        }
        return [];
    }

    /// <summary>The data of the EXIF chunk, without an "Exif\0\0" prefix if it has one.</summary>
    private static ReadOnlySpan<byte> FindInWebp(ReadOnlySpan<byte> b)
    {
        long i = 12;
        while (i + 8 <= b.Length)
        {
            var size = BinaryPrimitives.ReadUInt32LittleEndian(b[(int)(i + 4)..]);
            if (i + 8 + size > b.Length) return [];
            if (b.Slice((int)i, 4).SequenceEqual("EXIF"u8))
            {
                var data = b.Slice((int)i + 8, (int)size);
                return data.StartsWith(ExifPrefix) ? data[ExifPrefix.Length..] : data;
            }
            i += 8 + size + (size & 1);
        }
        return [];
    }

    /// <summary>The orientation in IFD0 of a TIFF block, "II" or "MM"; 1 when missing, malformed or out of range.</summary>
    private static int FromBlock(ReadOnlySpan<byte> t)
    {
        if (t.Length < 8) return 1;
        bool little;
        if (t[0] == (byte)'I' && t[1] == (byte)'I') little = true;
        else if (t[0] == (byte)'M' && t[1] == (byte)'M') little = false;
        else return 1;

        if (U16(t, 2, little) != 42) return 1;
        var ifd = U32(t, 4, little);
        if (ifd < 8 || ifd > (uint)(t.Length - 2)) return 1;
        var count = U16(t, (int)ifd, little);
        for (var k = 0; k < count; k++)
        {
            var entry = (long)ifd + 2 + 12L * k;
            if (entry + 12 > t.Length) return 1;
            var at = (int)entry;
            if (U16(t, at, little) != 0x0112) continue;
            var type = U16(t, at + 2, little);
            var value = type switch
            {
                3 => U16(t, at + 8, little),
                4 => U32(t, at + 8, little) > 8 ? 0 : (int)U32(t, at + 8, little),
                _ => 0,
            };
            return value is >= 1 and <= 8 ? value : 1;
        }
        return 1;
    }

    private static ushort U16(ReadOnlySpan<byte> t, int at, bool little) =>
        little ? BinaryPrimitives.ReadUInt16LittleEndian(t[at..]) : BinaryPrimitives.ReadUInt16BigEndian(t[at..]);

    private static uint U32(ReadOnlySpan<byte> t, int at, bool little) =>
        little ? BinaryPrimitives.ReadUInt32LittleEndian(t[at..]) : BinaryPrimitives.ReadUInt32BigEndian(t[at..]);
}

/// <summary>
/// Checks that a JPEG, PNG or WebP file is complete and finds where its image ends. A decoder fills in what is missing
/// of a cut-off file without complaint, so a file that ends early is caught here; bytes after the image's end
/// (such as a motion photo's video) are allowed and never decoded.
/// </summary>
internal static class PhotoStructure
{
    /// <summary>
    /// Walks the JPEG markers from SOI and returns whether the file reaches its EOI marker, with <paramref name="end"/>
    /// just after it. A JPEG whose first frame marker is not SOF0, SOF1 or SOF2 with 8-bit precision is refused too.
    /// </summary>
    public static bool IsCompleteJpeg(ReadOnlySpan<byte> b, out int end)
    {
        end = 0;
        if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) return false;
        var i = 2;
        var frameSeen = false;
        while (true)
        {
            // Find the next marker, skipping any stray bytes and fill bytes.
            while (i < b.Length && b[i] != 0xFF) i++;
            while (i < b.Length && b[i] == 0xFF) i++;
            if (i >= b.Length) return false;

            var marker = b[i++];
            if (marker == 0xD9) // EOI
            {
                end = i;
                return true;
            }
            if (marker is 0x01 or 0xD8 or (>= 0xD0 and <= 0xD7)) continue; // markers without a segment

            if (i + 2 > b.Length) return false;
            var segmentLength = (b[i] << 8) | b[i + 1];
            if (segmentLength < 2 || i + segmentLength > b.Length) return false;

            if (!frameSeen && IsFrameMarker(marker))
            {
                // Only Huffman-coded baseline, extended or progressive frames of 8 bits per sample are accepted.
                if (marker is not (0xC0 or 0xC1 or 0xC2) || segmentLength < 3 || b[i + 2] != 8) return false;
                frameSeen = true;
            }
            i += segmentLength;

            if (marker != 0xDA) continue;
            if (!frameSeen) return false; // a scan before any frame

            // Start of scan: skip the entropy-coded data up to the next real marker.
            while (true)
            {
                if (i >= b.Length) return false;
                if (b[i] != 0xFF) { i++; continue; }
                if (i + 1 >= b.Length) return false;
                var next = b[i + 1];
                if (next == 0x00 || next is >= 0xD0 and <= 0xD7) { i += 2; continue; } // stuffed byte or restart marker
                if (next == 0xFF) { i++; continue; } // fill byte
                break; // a marker: handled by the outer loop
            }
        }
    }

    /// <summary>SOF0-SOF15, without DHT (C4), JPG (C8) and DAC (CC).</summary>
    private static bool IsFrameMarker(byte marker) => marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC);

    /// <summary>
    /// Walks the PNG chunks from the signature: each must fit in the file with a correct CRC and the first must be IHDR.
    /// Complete when an IEND chunk is reached; <paramref name="end"/> is just after it.
    /// </summary>
    public static bool IsCompletePng(ReadOnlySpan<byte> b, out int end)
    {
        end = 0;
        var i = 8;
        var first = true;
        while (true)
        {
            if (i + 12 > b.Length) return false;
            var length = BinaryPrimitives.ReadUInt32BigEndian(b[i..]);
            if (length > (uint)(b.Length - i - 12)) return false;
            var type = b.Slice(i + 4, 4);
            if (first && !type.SequenceEqual("IHDR"u8)) return false;
            first = false;

            var stored = BinaryPrimitives.ReadUInt32BigEndian(b[(i + 8 + (int)length)..]);
            if (Crc32.Compute(b.Slice(i + 4, 4 + (int)length)) != stored) return false;

            i += 12 + (int)length;
            if (type.SequenceEqual("IEND"u8))
            {
                end = i;
                return true;
            }
        }
    }

    /// <summary>
    /// Checks that the RIFF container holds all the bytes it declares, and that each chunk fits in it.
    /// <paramref name="end"/> is 8 + the RIFF size; any bytes beyond it are allowed.
    /// </summary>
    public static bool IsCompleteWebp(ReadOnlySpan<byte> b, out int end)
    {
        end = 0;
        if (b.Length < 12) return false;
        var riffSize = BinaryPrimitives.ReadUInt32LittleEndian(b[4..]);
        if (riffSize < 4 || riffSize > (uint)(b.Length - 8)) return false;

        long riffEnd = 8L + riffSize;
        long i = 12;
        var chunks = 0;
        while (i < riffEnd)
        {
            if (i + 8 > riffEnd) return false;
            var chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(b[(int)(i + 4)..]);
            long next = i + 8 + chunkSize + (chunkSize & 1);
            // The last chunk's padding byte is sometimes left out.
            if (next > riffEnd && i + 8 + chunkSize != riffEnd) return false;
            i = next;
            chunks++;
        }
        end = (int)riffEnd;
        return chunks > 0;
    }
}

/// <summary>The CRC-32 that PNG chunks carry.</summary>
internal static class Crc32
{
    private static readonly uint[] Table = MakeTable();

    private static uint[] MakeTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    public static uint Compute(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes) crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }
}
