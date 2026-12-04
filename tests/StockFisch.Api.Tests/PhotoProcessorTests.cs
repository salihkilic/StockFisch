using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using StockFisch.Api.Parts;

namespace StockFisch.Api.Tests;

public class PhotoProcessorTests
{
    private static PhotoResult Process(byte[] bytes) =>
        PhotoProcessor.Process(bytes.AsMemory(0, Math.Min(bytes.Length, PhotoProcessor.BytesToHold)), bytes.Length > PhotoProcessor.MaxUploadBytes);

    private static string[] Codes(PhotoResult result) => result.Errors.Select(e => e.Code).ToArray();

    [Fact]
    public void Png_is_accepted()
    {
        var result = Process(TestImages.Png(40, 30));
        Assert.Equal("image/png", result.Photo?.ContentType);
        Assert.Equal((40, 30), (result.Photo!.Width, result.Photo.Height));
    }

    [Fact]
    public void Jpeg_is_accepted() => Assert.Equal("image/jpeg", Process(TestImages.Jpeg(40, 30)).Photo?.ContentType);

    [Fact]
    public void Webp_is_accepted() => Assert.Equal("image/webp", Process(TestImages.Webp(40, 30)).Photo?.ContentType);

    public static TheoryData<string, byte[]> NotAccepted()
    {
        var jpeg = TestImages.Jpeg(400, 300);
        return new()
        {
            { "gif", TestImages.Gif(40, 30) },
            { "bmp", TestImages.Bmp(40, 30) },
            { "text", Encoding.UTF8.GetBytes("This is not a photo.") },
            { "truncated jpeg", jpeg[..(jpeg.Length / 2)] },
            { "truncated png", TestImages.Png(400, 300)[..60] },
            { "half png", TestImages.NoisyPng(400, 300)[..240000] },
            { "half webp", TestImages.Webp(400, 300)[..(TestImages.Webp(400, 300).Length / 2)] },
            { "jpeg without end", jpeg[..^2] },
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
    public void A_photo_of_exactly_10_MB_is_accepted()
    {
        var padded = TestImages.PadPng(TestImages.Png(300, 200), PhotoProcessor.MaxUploadBytes);
        Assert.Equal(10_485_760, padded.Length);
        Assert.Equal(300, Image.Identify(padded).Width);

        var result = Process(padded);

        Assert.NotNull(result.Photo);
        Assert.True(result.Photo.Bytes.Length <= PhotoProcessor.MaxKeptBytes);
    }

    [Fact]
    public void A_photo_one_byte_over_10_MB_gives_photoTooLarge()
    {
        var padded = TestImages.PadPng(TestImages.Png(300, 200), PhotoProcessor.MaxUploadBytes + 1);
        Assert.Equal(["photoTooLarge"], Codes(Process(padded)));
    }

    [Fact]
    public void A_large_file_that_is_not_a_photo_gives_photoType_and_photoTooLarge()
    {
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
        Assert.IsType<PngFormat>(Image.DetectFormat(photo.Bytes));
        var info = Image.Identify(photo.Bytes);
        Assert.Equal((info.Width, info.Height), (photo.Width, photo.Height));
        Assert.True(photo.Width < 1200 && photo.Height < 800);
        Assert.InRange(photo.Width * 800.0 / 1200, photo.Height - 1, photo.Height + 1);
    }

    [Fact]
    public void The_preview_fits_within_128_and_keeps_proportions()
    {
        var photo = Process(TestImages.Jpeg(800, 600)).Photo!;
        var info = Image.Identify(photo.Thumbnail);
        Assert.IsType<PngFormat>(Image.DetectFormat(photo.Thumbnail));
        Assert.Equal((128, 96), (info.Width, info.Height));
    }

    [Fact]
    public void A_small_photo_preview_is_not_enlarged()
    {
        var photo = Process(TestImages.Png(40, 30)).Photo!;
        var info = Image.Identify(photo.Thumbnail);
        Assert.Equal((40, 30), (info.Width, info.Height));
    }

    [Fact]
    public void Lossless_webp_is_accepted()
    {
        var webp = MoreTestImages.Encode(60, 40, new SixLabors.ImageSharp.Formats.Webp.WebpEncoder { FileFormat = SixLabors.ImageSharp.Formats.Webp.WebpFileFormatType.Lossless });
        Assert.Equal("image/webp", Process(webp).Photo?.ContentType);
    }

    [Fact]
    public void The_size_is_given_as_displayed_after_orientation()
    {
        // Orientation 6: rotate 90 degrees to display.
        var jpeg = MoreTestImages.Encode(60, 40, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder(), orientation: 6);
        var photo = Process(jpeg).Photo!;
        Assert.Equal(jpeg, photo.Bytes);
        Assert.Equal((40, 60), (photo.Width, photo.Height));
        var thumb = Image.Identify(photo.Thumbnail);
        Assert.Equal((40, 60), (thumb.Width, thumb.Height));
    }

    [Fact]
    public void A_large_jpeg_is_shrunk_and_stays_jpeg()
    {
        var jpeg = MoreTestImages.Encode(2000, 1500, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder { Quality = 100 }, noisy: true);
        Assert.True(jpeg.Length > PhotoProcessor.MaxKeptBytes);

        var photo = Process(jpeg).Photo!;

        Assert.True(photo.Bytes.Length <= PhotoProcessor.MaxKeptBytes);
        Assert.Equal("image/jpeg", photo.ContentType);
        Assert.IsType<SixLabors.ImageSharp.Formats.Jpeg.JpegFormat>(Image.DetectFormat(photo.Bytes));
        var info = Image.Identify(photo.Bytes);
        Assert.Equal((info.Width, info.Height), (photo.Width, photo.Height));
    }
}
