using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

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

        if (format is null) return Refused(PartErrors.PhotoTypeError());

        var complete =
            format == Jpeg ? PhotoStructure.IsCompleteJpeg(bytes.Span)
            : format == Webp ? PhotoStructure.IsCompleteWebp(bytes.Span)
            : true;
        if (!complete) return Refused(PartErrors.PhotoTypeError());

        Image image;
        try
        {
            image = Image.Load(bytes.Span);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return Refused(PartErrors.PhotoTypeError());
        }

        using (image)
        {
            // The image as displayed.
            image.Mutate(x => x.AutoOrient());
            var thumbnail = MakeThumbnail(image);

            if (bytes.Length <= MaxKeptBytes)
            {
                return new PhotoResult([], new KeptPhoto(bytes.ToArray(), format.ContentType, image.Width, image.Height, thumbnail));
            }

            var (shrunk, width, height) = Shrink(image, format, bytes.Length);
            return new PhotoResult([], new KeptPhoto(shrunk, format.ContentType, width, height, thumbnail));
        }
    }

    private static PhotoResult Refused(PartError error) => new([error], null);

    private sealed record AcceptedFormat(string ContentType, Func<IImageEncoder> Encoder);

    private static readonly AcceptedFormat Jpeg = new("image/jpeg", () => new JpegEncoder { Quality = 85 });
    private static readonly AcceptedFormat Png = new("image/png", () => new PngEncoder());
    private static readonly AcceptedFormat Webp = new("image/webp", () => new WebpEncoder { FileFormat = WebpFileFormatType.Lossy, Quality = 85 });

    /// <summary>The accepted format detected from the content, or null when it is none of them.</summary>
    private static AcceptedFormat? DetectAcceptedFormat(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return null;
        IImageFormat detected;
        try
        {
            detected = Image.DetectFormat(bytes);
        }
        catch (Exception e) when (e is ImageFormatException or NotSupportedException or ArgumentException)
        {
            return null;
        }

        return detected switch
        {
            JpegFormat => Jpeg,
            PngFormat => Png,
            WebpFormat => Webp,
            _ => null,
        };
    }

    /// <summary>
    /// Resizes the oriented original, keeping proportions, and re-encodes it in its own format until the result
    /// is at most <see cref="MaxKeptBytes"/>. Each round starts again from the original.
    /// </summary>
    private static (byte[] Bytes, int Width, int Height) Shrink(Image original, AcceptedFormat format, long originalLength)
    {
        // Only the first frame is kept of an animated photo.
        while (original.Frames.Count > 1) original.Frames.RemoveFrame(original.Frames.Count - 1);

        var encoder = format.Encoder();
        double factor = 1;
        long lastSize = originalLength;
        while (true)
        {
            factor *= Math.Min(0.95, Math.Sqrt((double)MaxKeptBytes / lastSize));
            var width = Math.Max(1, (int)Math.Round(original.Width * factor));
            var height = Math.Max(1, (int)Math.Round(original.Height * factor));

            using var resized = original.Clone(x => x.Resize(width, height));
            using var output = new MemoryStream();
            resized.Save(output, encoder);
            lastSize = output.Length;
            if (lastSize <= MaxKeptBytes) return (output.ToArray(), width, height);
            if (width == 1 && height == 1)
            {
                // Can't get any smaller; never happens in practice for the accepted formats.
                return (output.ToArray(), width, height);
            }
        }
    }

    /// <summary>A PNG preview that fits within 128 x 128, never enlarged.</summary>
    private static byte[] MakeThumbnail(Image oriented)
    {
        using var copy = oriented.Frames.CloneFrame(0);
        if (copy.Width > ThumbnailSize || copy.Height > ThumbnailSize)
        {
            copy.Mutate(x => x.Resize(new ResizeOptions
            {
                Mode = ResizeMode.Max,
                Size = new Size(ThumbnailSize, ThumbnailSize),
            }));
        }
        using var output = new MemoryStream();
        copy.Save(output, new PngEncoder());
        return output.ToArray();
    }
}

/// <summary>
/// Checks that a JPEG or WebP file is complete. ImageSharp decodes a cut-off JPEG or WebP without complaint,
/// filling in what is missing, so a file that ends early is caught here.
/// </summary>
internal static class PhotoStructure
{
    /// <summary>Walks the JPEG markers from SOI and returns whether the file reaches its EOI marker.</summary>
    public static bool IsCompleteJpeg(ReadOnlySpan<byte> b)
    {
        if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) return false;
        var i = 2;
        while (true)
        {
            // Find the next marker, skipping any stray bytes and fill bytes.
            while (i < b.Length && b[i] != 0xFF) i++;
            while (i < b.Length && b[i] == 0xFF) i++;
            if (i >= b.Length) return false;

            var marker = b[i++];
            if (marker == 0xD9) return true; // EOI
            if (marker is 0x01 or 0xD8 or (>= 0xD0 and <= 0xD7)) continue; // markers without a segment

            if (i + 2 > b.Length) return false;
            var segmentLength = (b[i] << 8) | b[i + 1];
            if (segmentLength < 2 || i + segmentLength > b.Length) return false;
            i += segmentLength;

            if (marker != 0xDA) continue;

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

    /// <summary>Checks that the RIFF container holds all the bytes it declares, and that each chunk fits in it.</summary>
    public static bool IsCompleteWebp(ReadOnlySpan<byte> b)
    {
        if (b.Length < 12) return false;
        var riffSize = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(b[4..]);
        if (riffSize < 4 || riffSize > (uint)(b.Length - 8)) return false;

        long end = 8L + riffSize;
        long i = 12;
        var chunks = 0;
        while (i < end)
        {
            if (i + 8 > end) return false;
            var chunkSize = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(b[(int)(i + 4)..]);
            long next = i + 8 + chunkSize + (chunkSize & 1);
            // The last chunk's padding byte is sometimes left out.
            if (next > end && i + 8 + chunkSize != end) return false;
            i = next;
            chunks++;
        }
        return chunks > 0;
    }
}
