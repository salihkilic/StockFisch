using System.Text;
using SkiaSharp;

namespace StockFisch.Api.Tests;

/// <summary>The test images are what they claim to be.</summary>
public class TestImagesTests
{
    public static TheoryData<string, byte[], SKEncodedImageFormat, int, int> Made() => new()
    {
        { "png", TestImages.Png(40, 30), SKEncodedImageFormat.Png, 40, 30 },
        { "jpeg", TestImages.Jpeg(40, 30), SKEncodedImageFormat.Jpeg, 40, 30 },
        { "webp", TestImages.Webp(40, 30), SKEncodedImageFormat.Webp, 40, 30 },
        { "lossless webp", TestImages.LosslessWebp(40, 30), SKEncodedImageFormat.Webp, 40, 30 },
        { "noisy png", TestImages.NoisyPng(40, 30), SKEncodedImageFormat.Png, 40, 30 },
        { "encode jpeg", TestImages.Encode(50, 20, SKEncodedImageFormat.Jpeg, 70), SKEncodedImageFormat.Jpeg, 50, 20 },
        { "jpeg orientation", TestImages.WithJpegOrientation(TestImages.Jpeg(60, 40), 6), SKEncodedImageFormat.Jpeg, 60, 40 },
        { "png orientation", TestImages.WithPngOrientation(TestImages.Png(60, 40), 6), SKEncodedImageFormat.Png, 60, 40 },
        { "webp orientation", TestImages.WithWebpOrientation(TestImages.Webp(60, 40), 6), SKEncodedImageFormat.Webp, 60, 40 },
        { "animated png", TestImages.AnimatedPng(20, 10), SKEncodedImageFormat.Png, 20, 10 },
        { "trailing bytes", TestImages.WithTrailingBytes(TestImages.Png(20, 10), 1000), SKEncodedImageFormat.Png, 20, 10 },
        { "sof1", TestImages.JpegWithSof(TestImages.Jpeg(20, 10), 0xC1, 8), SKEncodedImageFormat.Jpeg, 20, 10 },
        { "gif", TestImages.Gif(40, 30), SKEncodedImageFormat.Gif, 40, 30 },
        { "bmp", TestImages.Bmp(40, 30), SKEncodedImageFormat.Bmp, 40, 30 },
    };

    [Theory]
    [MemberData(nameof(Made))]
    public void Each_helper_makes_the_intended_format_and_size(string what, byte[] bytes, SKEncodedImageFormat format, int width, int height)
    {
        Assert.True(TestImages.Identify(bytes) == (format, width, height), what);
    }

    [Fact]
    public void Gif_and_bmp_have_their_signatures_and_decode_whole()
    {
        Assert.Equal("GIF89a", Encoding.ASCII.GetString(TestImages.Gif(40, 30), 0, 6));
        Assert.Equal("BM", Encoding.ASCII.GetString(TestImages.Bmp(40, 30), 0, 2));
        foreach (var file in new[] { TestImages.Gif(40, 30), TestImages.Bmp(41, 30) })
        {
            using var data = SKData.CreateCopy(file);
            using var codec = SKCodec.Create(data);
            using var bitmap = new SKBitmap(codec.Info);
            Assert.Equal(SKCodecResult.Success, codec.GetPixels(bitmap.Info, bitmap.GetPixels()));
        }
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
    public void Hand_written_pngs_decode_whole(int colourType, int bitDepth)
    {
        var png = TestImages.HandPng(13, 7, colourType, bitDepth);
        using var data = SKData.CreateCopy(png);
        using var codec = SKCodec.Create(data);
        Assert.Equal((13, 7), (codec.Info.Width, codec.Info.Height));
        using var bitmap = new SKBitmap(codec.Info.Width, codec.Info.Height);
        Assert.Equal(SKCodecResult.Success, codec.GetPixels(bitmap.Info, bitmap.GetPixels()));
    }

    [Fact]
    public void Animated_png_has_two_frames_and_the_first_is_red()
    {
        var png = TestImages.AnimatedPng(20, 10);
        Assert.True(TestImages.IndexOfChunk(png, "acTL") > 0);
        Assert.True(TestImages.IndexOfChunk(png, "fdAT") > 0);
        Assert.Equal(new SKColor(255, 0, 0), TestImages.PixelAt(png, 5, 5));
    }

    [Fact]
    public void Lossless_webp_is_a_vp8l_file()
    {
        Assert.Equal("VP8L", Encoding.ASCII.GetString(TestImages.LosslessWebp(40, 30), 12, 4));
        Assert.Equal("VP8 ", Encoding.ASCII.GetString(TestImages.Webp(40, 30), 12, 4));
    }

    [Fact]
    public void Damaged_pngs_are_damaged_as_described()
    {
        var png = TestImages.Png(40, 30);
        Assert.Equal(png.Length - 12, TestImages.PngWithoutIend(png).Length);
        Assert.Equal(-1, TestImages.IndexOfChunk(TestImages.PngWithoutIend(png), "IEND"));
        Assert.NotEqual(png, TestImages.PngWithBadIdatCrc(png));
        Assert.Equal(png.Length, TestImages.PngWithBadIdatCrc(png).Length);
        Assert.Equal(-1, TestImages.IndexOfChunk(TestImages.AnimatedPngCut(20, 10), "IEND"));
    }
}
