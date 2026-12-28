using System;
using System.IO;
using System.Threading.Tasks;
using ImageMagick;
using PhotoSorter.Core.Services.Implementations;
using SkiaSharp;

namespace PhotoSorter.Tests.Services;

public sealed class StandardImageDecoderTests : IDisposable
{
    private readonly string _root;

    public StandardImageDecoderTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "PhotoSorterTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Theory]
    [InlineData("sample.png")]
    [InlineData("sample.jpg")]
    [InlineData("sample.webp")]
    [InlineData("sample.bmp")]
    public async Task LoadDisplayBytesAsync_PassesNativelyDisplayableFormatsThroughUnchanged(string fileName)
    {
        var path = Path.Combine(_root, fileName);
        TestImages.Write(path, 4, 3);

        var sut = new StandardImageDecoder();

        var bytes = await sut.LoadDisplayBytesAsync(path);

        Assert.Equal(await File.ReadAllBytesAsync(path), bytes);
    }

    [Theory] // TIFF is mandatory per SoftwareDesign.md but not decodable by Avalonia/Skia.
    [InlineData("sample.tif")]
    [InlineData("sample.tiff")]
    public async Task LoadDisplayBytesAsync_ReencodesTiffAsJpeg(string fileName)
    {
        var path = Path.Combine(_root, fileName);
        TestImages.Write(path, 4, 3);

        var sut = new StandardImageDecoder();

        var bytes = await sut.LoadDisplayBytesAsync(path);

        Assert.Equal((4, 3, SKEncodedImageFormat.Jpeg), TestImages.Inspect(bytes));
    }

    [Theory] // Not decodable by Avalonia/Skia. HEIC takes the same path, but Magick can't write a sample.
    [InlineData(MagickFormat.Avif)]
    [InlineData(MagickFormat.Jxl)]
    [InlineData(MagickFormat.Jp2)]
    public async Task LoadDisplayBytesAsync_ReencodesModernFormatsAsJpeg(MagickFormat format)
    {
        var path = Path.Combine(_root, "sample");
        using (var image = new MagickImage(MagickColors.CornflowerBlue, 64, 48))
        {
            await image.WriteAsync(path, format);
        }

        var bytes = await new StandardImageDecoder().LoadDisplayBytesAsync(path);

        Assert.Equal((64, 48, SKEncodedImageFormat.Jpeg), TestImages.Inspect(bytes));
        using var decoded = SKBitmap.Decode(bytes);
        var pixel = decoded.GetPixel(32, 24);
        Assert.InRange(pixel.Red, 90, 110);
        Assert.InRange(pixel.Blue, 227, 247);
    }

    [Fact]
    public async Task LoadDisplayBytesAsync_ForSvgContent_IsRejected()
    {
        var path = Path.Combine(_root, "disguised.heic");
        await File.WriteAllTextAsync(path, """<?xml version="1.0"?><svg xmlns="http://www.w3.org/2000/svg" width="9" height="9"/>""");

        await Assert.ThrowsAsync<InvalidDataException>(() => new StandardImageDecoder().LoadDisplayBytesAsync(path));
    }

    [Fact]
    public async Task LoadDisplayBytesAsync_ForNonImageContent_ThrowsInvalidDataException()
    {
        var path = Path.Combine(_root, "broken.jpg");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4, 5]);

        var sut = new StandardImageDecoder();

        await Assert.ThrowsAsync<InvalidDataException>(() => sut.LoadDisplayBytesAsync(path));
    }

    [Theory]
    [InlineData("large.jpg")]
    [InlineData("large.png")]
    [InlineData("large.tif")]
    public async Task StandardThumbnailGenerator_FitsWithin100Pixels_KeepingAspectRatio(string fileName)
    {
        var path = Path.Combine(_root, fileName);
        TestImages.Write(path, 400, 200);

        var sut = new StandardThumbnailGenerator();

        var png = await sut.GenerateAsync(path);

        Assert.Equal((100, 50, SKEncodedImageFormat.Png), TestImages.Inspect(png));
    }
}
