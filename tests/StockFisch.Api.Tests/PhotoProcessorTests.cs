using System.Text;
using SkiaSharp;
using StockFisch.Api.Parts;

namespace StockFisch.Api.Tests;

public class PhotoProcessorTests
{
    private static PhotoResult Process(byte[] bytes) =>
        PhotoProcessor.Process(bytes.AsMemory(0, Math.Min(bytes.Length, PhotoProcessor.BytesToHold)), bytes.Length > PhotoProcessor.MaxUploadBytes);

    private static string[] Codes(PhotoResult result) => result.Errors.Select(e => e.Code).ToArray();

    public static TheoryData<string, byte[], string> Accepted() => new()
    {
        { "png", TestImages.Png(40, 30), "image/png" },
        { "jpeg", TestImages.Jpeg(40, 30), "image/jpeg" },
        { "lossy webp", TestImages.Webp(40, 30), "image/webp" },
        { "lossless webp", TestImages.LosslessWebp(40, 30), "image/webp" },
    };

    [Theory]
    [MemberData(nameof(Accepted))]
    public void Accepted_formats_have_their_type_and_size(string what, byte[] bytes, string contentType)
    {
        var photo = Process(bytes).Photo;
        Assert.True(photo is not null, what);
        Assert.Equal(contentType, photo.ContentType);
        Assert.Equal((40, 30), (photo.Width, photo.Height));
        Assert.Equal(bytes, photo.Bytes);
    }

    public static TheoryData<string, byte[]> NotAccepted()
    {
        var jpeg = TestImages.Jpeg(400, 300);
        var webp = TestImages.Webp(400, 300);
        return new()
        {
            { "gif", TestImages.Gif(40, 30) },
            { "bmp", TestImages.Bmp(40, 30) },
            { "text", Encoding.UTF8.GetBytes("This is not a photo.") },
            { "truncated jpeg", jpeg[..(jpeg.Length / 2)] },
            { "truncated png", TestImages.Png(400, 300)[..60] },
            { "half png", TestImages.NoisyPng(400, 300)[..240000] },
            { "half webp", webp[..(webp.Length / 2)] },
            { "jpeg without end", jpeg[..^2] },
            { "png without iend", TestImages.PngWithoutIend(TestImages.Png(400, 300)) },
            { "png with a bad idat crc", TestImages.PngWithBadIdatCrc(TestImages.Png(400, 300)) },
            { "animated png cut in its second frame", TestImages.AnimatedPngCut(40, 30) },
            { "arithmetic jpeg", TestImages.JpegWithSof(TestImages.Jpeg(40, 30), 0xC9, 8) },
            { "lossless jpeg", TestImages.JpegWithSof(TestImages.Jpeg(40, 30), 0xC3, 8) },
            { "12-bit jpeg", TestImages.JpegWithSof(TestImages.Jpeg(40, 30), 0xC0, 12) },
            { "empty", [] },
        };
    }

    [Theory]
    [MemberData(nameof(NotAccepted))]
    public void Other_files_give_photoType(string what, byte[] bytes)
    {
        var result = Process(bytes);
        Assert.Null(result.Photo);
        Assert.True(Codes(result) is ["photoType"], what);
    }

    [Fact]
    public void Sof1_with_8_bits_is_accepted()
    {
        var photo = Process(TestImages.JpegWithSof(TestImages.Jpeg(40, 30), 0xC1, 8)).Photo;
        Assert.NotNull(photo);
        Assert.Equal((40, 30), (photo.Width, photo.Height));
    }

    public static TheoryData<string, byte[]> WithTrailing() => new()
    {
        { "jpeg", TestImages.WithTrailingBytes(TestImages.Jpeg(60, 40), 1000) },
        { "png", TestImages.WithTrailingBytes(TestImages.Png(60, 40), 1000) },
        { "webp", TestImages.WithTrailingBytes(TestImages.Webp(60, 40), 1000) },
    };

    [Theory]
    [MemberData(nameof(WithTrailing))]
    public void Bytes_after_the_image_are_allowed_and_kept(string what, byte[] bytes)
    {
        var photo = Process(bytes).Photo;
        Assert.True(photo is not null, what);
        Assert.Equal(bytes, photo.Bytes);
        Assert.Equal((60, 40), (photo.Width, photo.Height));
    }

    [Fact]
    public void A_large_jpeg_with_trailing_bytes_is_shrunk_without_them()
    {
        var jpeg = TestImages.WithTrailingBytes(TestImages.Encode(2000, 1500, SKEncodedImageFormat.Jpeg, 100, noisy: true), 1000);
        Assert.True(jpeg.Length > PhotoProcessor.MaxKeptBytes);

        var photo = Process(jpeg).Photo!;

        Assert.True(photo.Bytes.Length <= PhotoProcessor.MaxKeptBytes);
        Assert.Equal([0xFF, 0xD9], photo.Bytes[^2..]);
        Assert.Equal((SKEncodedImageFormat.Jpeg, photo.Width, photo.Height), TestImages.Identify(photo.Bytes));
    }

    public static TheoryData<int, int> PngKinds() => new()
    {
        { 0, 1 }, { 0, 2 }, { 0, 4 }, { 0, 8 }, { 0, 16 },
        { 2, 8 }, { 2, 16 },
        { 3, 1 }, { 3, 2 }, { 3, 4 }, { 3, 8 },
        { 4, 8 }, { 4, 16 },
        { 6, 8 }, { 6, 16 },
    };

    [Theory]
    [MemberData(nameof(PngKinds))]
    public void Every_png_colour_type_and_bit_depth_is_accepted(int colourType, int bitDepth)
    {
        var photo = Process(TestImages.HandPng(37, 23, colourType, bitDepth)).Photo;
        Assert.NotNull(photo);
        Assert.Equal(("image/png", 37, 23), (photo.ContentType, photo.Width, photo.Height));
    }

    [Fact]
    public void Over_100_million_pixels_gives_photoType_and_exactly_100_million_is_accepted()
    {
        var png = TestImages.HandPng(10_000, 10_000, 0, 1);
        Assert.True(png.Length < PhotoProcessor.MaxUploadBytes);

        Assert.Equal(["photoType"], Codes(Process(TestImages.WithIhdrSize(png, 10_001, 10_000))));

        var photo = Process(png).Photo;
        Assert.NotNull(photo);
        Assert.Equal((10_000, 10_000), (photo.Width, photo.Height));
        Assert.Equal((SKEncodedImageFormat.Png, 128, 128), TestImages.Identify(photo.Thumbnail));
    }

    [Fact]
    public void A_photo_of_exactly_10_MB_is_accepted_and_shrunk()
    {
        var padded = TestImages.PadPng(TestImages.Png(300, 200), PhotoProcessor.MaxUploadBytes);
        Assert.Equal(10_485_760, padded.Length);
        Assert.Equal(300, TestImages.Identify(padded).Width);

        var result = Process(padded);

        Assert.NotNull(result.Photo);
        Assert.True(result.Photo.Bytes.Length <= PhotoProcessor.MaxKeptBytes);
        Assert.True(result.Photo.Width < 300 && result.Photo.Height < 200);
    }

    [Fact]
    public void A_photo_one_byte_over_10_MB_gives_photoTooLarge_also_when_cut_off()
    {
        var png = TestImages.Png(300, 200);
        Assert.Equal(["photoTooLarge"], Codes(Process(TestImages.PadPng(png, PhotoProcessor.MaxUploadBytes + 1))));
        var cut = TestImages.PadPng(png, PhotoProcessor.MaxUploadBytes + 100)[..(PhotoProcessor.MaxUploadBytes + 1)];
        Assert.Equal(["photoTooLarge"], Codes(Process(cut)));
    }

    [Fact]
    public void A_large_file_that_is_not_a_photo_gives_photoType_and_photoTooLarge()
    {
        Assert.Equal(["photoType", "photoTooLarge"], Codes(Process(new byte[PhotoProcessor.MaxUploadBytes + 1])));
        var bytes = new byte[PhotoProcessor.BytesToHold];
        Assert.Equal(["photoType", "photoTooLarge"], Codes(PhotoProcessor.Process(bytes, overLimit: true)));
    }

    [Fact]
    public void A_photo_of_at_most_2_MB_is_kept_byte_for_byte()
    {
        var padded = TestImages.PadPng(TestImages.Png(300, 200), PhotoProcessor.MaxKeptBytes);
        var result = Process(padded);
        Assert.Equal(padded, result.Photo?.Bytes);
        Assert.Equal((300, 200), (result.Photo!.Width, result.Photo.Height));
    }

    [Fact]
    public void A_noisy_png_over_2_MB_is_shrunk_and_stays_png()
    {
        var original = TestImages.NoisyPng(1200, 800);
        Assert.True(original.Length > PhotoProcessor.MaxKeptBytes);

        var photo = Process(original).Photo;

        Assert.NotNull(photo);
        Assert.True(photo.Bytes.Length <= PhotoProcessor.MaxKeptBytes);
        Assert.Equal("image/png", photo.ContentType);
        Assert.Equal((SKEncodedImageFormat.Png, photo.Width, photo.Height), TestImages.Identify(photo.Bytes));
        Assert.True(photo.Width < 1200 && photo.Height < 800);
        AssertProportions(1200, 800, photo.Width, photo.Height);
    }

    [Fact]
    public void A_large_jpeg_is_shrunk_and_stays_jpeg()
    {
        var jpeg = TestImages.Encode(2000, 1500, SKEncodedImageFormat.Jpeg, 100, noisy: true);
        Assert.True(jpeg.Length > PhotoProcessor.MaxKeptBytes);

        var photo = Process(jpeg).Photo!;

        Assert.True(photo.Bytes.Length <= PhotoProcessor.MaxKeptBytes);
        Assert.Equal("image/jpeg", photo.ContentType);
        Assert.Equal((SKEncodedImageFormat.Jpeg, photo.Width, photo.Height), TestImages.Identify(photo.Bytes));
        Assert.True(photo.Width < 2000 && photo.Height < 1500);
        AssertProportions(2000, 1500, photo.Width, photo.Height);
    }

    private static void AssertProportions(int originalWidth, int originalHeight, int width, int height)
    {
        Assert.InRange(width - (double)originalWidth * height / originalHeight, -1, 1);
        Assert.InRange(height - (double)originalHeight * width / originalWidth, -1, 1);
    }

    [Theory]
    [InlineData(800, 600, 128, 96)]
    [InlineData(40, 30, 40, 30)]
    [InlineData(1000, 710, 128, 91)]
    [InlineData(600, 800, 96, 128)]
    public void The_preview_fits_within_128_never_enlarged(int width, int height, int previewWidth, int previewHeight)
    {
        var photo = Process(TestImages.Jpeg(width, height)).Photo!;
        Assert.Equal((SKEncodedImageFormat.Png, previewWidth, previewHeight), TestImages.Identify(photo.Thumbnail));
    }

    [Fact]
    public void A_jpeg_with_orientation_6_is_kept_and_given_upright()
    {
        var jpeg = TestImages.WithJpegOrientation(TestImages.Jpeg(60, 40), 6);
        var photo = Process(jpeg).Photo!;
        Assert.Equal(jpeg, photo.Bytes);
        Assert.Equal((40, 60), (photo.Width, photo.Height));
        Assert.Equal((SKEncodedImageFormat.Png, 40, 60), TestImages.Identify(photo.Thumbnail));
    }

    public static TheoryData<string, byte[]> TurnedPngAndWebp() => new()
    {
        { "png", TestImages.WithPngOrientation(TestImages.Png(60, 40), 6) },
        { "webp", TestImages.WithWebpOrientation(TestImages.Webp(60, 40), 6) },
    };

    [Theory]
    [MemberData(nameof(TurnedPngAndWebp))]
    public void The_orientation_counts_in_png_and_webp(string what, byte[] bytes)
    {
        var photo = Process(bytes).Photo;
        Assert.True(photo is not null, what);
        Assert.Equal(bytes, photo.Bytes);
        Assert.Equal((40, 60), (photo.Width, photo.Height));
        Assert.Equal((SKEncodedImageFormat.Png, 40, 60), TestImages.Identify(photo.Thumbnail));
    }

    /// <summary>
    /// For each orientation, which stored pixel shows at the upright top-left and top-right corners
    /// of a 60 x 40 photo.
    /// </summary>
    [Theory]
    [InlineData(1, 0, 0, 59, 0)]
    [InlineData(2, 59, 0, 0, 0)]
    [InlineData(3, 59, 39, 0, 39)]
    [InlineData(4, 0, 39, 59, 39)]
    [InlineData(5, 0, 0, 0, 39)]
    [InlineData(6, 0, 39, 0, 0)]
    [InlineData(7, 59, 39, 59, 0)]
    [InlineData(8, 59, 0, 59, 39)]
    public void Every_orientation_is_turned_upright(ushort orientation, int leftX, int leftY, int rightX, int rightY)
    {
        var photo = Process(TestImages.WithPngOrientation(TestImages.Png(60, 40), orientation)).Photo!;
        var swap = orientation >= 5;
        Assert.Equal(swap ? (40, 60) : (60, 40), (photo.Width, photo.Height));

        static SKColor Stored(int x, int y) => new((byte)(x * 7), (byte)(y * 5), 128);
        Assert.Equal(Stored(leftX, leftY), TestImages.PixelAt(photo.Thumbnail, 0, 0));
        Assert.Equal(Stored(rightX, rightY), TestImages.PixelAt(photo.Thumbnail, photo.Width - 1, 0));
    }

    [Fact]
    public void A_large_jpeg_with_orientation_6_is_shrunk_to_upright_pixels_without_exif()
    {
        var jpeg = TestImages.WithJpegOrientation(TestImages.Encode(2000, 1500, SKEncodedImageFormat.Jpeg, 100, noisy: true), 6);
        Assert.True(jpeg.Length > PhotoProcessor.MaxKeptBytes);

        var photo = Process(jpeg).Photo!;

        Assert.True(photo.Bytes.Length <= PhotoProcessor.MaxKeptBytes);
        Assert.Equal((SKEncodedImageFormat.Jpeg, photo.Width, photo.Height), TestImages.Identify(photo.Bytes));
        Assert.True(photo.Height > photo.Width);
        AssertProportions(1500, 2000, photo.Width, photo.Height);
        Assert.False(HasExifSegment(photo.Bytes));
    }

    private static bool HasExifSegment(byte[] jpeg)
    {
        var i = 2;
        while (i + 4 <= jpeg.Length && jpeg[i] == 0xFF && jpeg[i + 1] != 0xDA)
        {
            var length = (jpeg[i + 2] << 8) | jpeg[i + 3];
            if (jpeg[i + 1] == 0xE1 && Encoding.ASCII.GetString(jpeg, i + 4, 4) == "Exif") return true;
            i += 2 + length;
        }
        return false;
    }

    [Fact]
    public void Big_endian_exif_counts_and_a_bad_value_means_upright()
    {
        byte[] mm = [(byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8, 0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0, 0, 0, 0, 0];
        var png = TestImages.Png(60, 40);
        byte[] withMm = [.. png.AsSpan(0, 33), .. TestImages.PngChunk("eXIf", mm), .. png.AsSpan(33)];
        var turned = Process(withMm).Photo!;
        Assert.Equal((40, 60), (turned.Width, turned.Height));

        var outOfRange = Process(TestImages.WithPngOrientation(png, 9)).Photo!;
        Assert.Equal((60, 40), (outOfRange.Width, outOfRange.Height));
    }

    [Fact]
    public void An_animated_png_is_kept_and_its_first_frame_gives_size_and_preview()
    {
        var png = TestImages.AnimatedPng(60, 40);
        var photo = Process(png).Photo!;
        Assert.Equal(png, photo.Bytes);
        Assert.Equal((60, 40), (photo.Width, photo.Height));
        Assert.Equal((SKEncodedImageFormat.Png, 60, 40), TestImages.Identify(photo.Thumbnail));
        Assert.Equal(new SKColor(255, 0, 0), TestImages.PixelAt(photo.Thumbnail, 30, 20));
    }
}
