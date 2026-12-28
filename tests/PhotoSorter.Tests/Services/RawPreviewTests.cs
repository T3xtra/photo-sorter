using System;
using System.IO;
using System.Threading.Tasks;
using PhotoSorter.Core.Services.Implementations;
using SkiaSharp;

namespace PhotoSorter.Tests.Services;

public sealed class RawPreviewTests : IDisposable
{
    private readonly string _root;

    public RawPreviewTests()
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

    /// <summary>A RAW file with a 600x400 sensor and the given preview.</summary>
    private string CreateRawFile(string fileName, byte[] previewJpeg, int previewWidth, int previewHeight)
    {
        var path = Path.Combine(_root, fileName);
        File.WriteAllBytes(path, MinimalRawBuilder.Build(600, 400, previewJpeg, previewWidth, previewHeight));
        return path;
    }

    [Theory]
    [InlineData("sample.arw")]
    [InlineData("DSC [1] %d.ARW")] // characters Magick would interpret in a path
    public async Task RawPreviewImageDecoder_ReturnsEmbeddedJpegWithoutReencoding(string fileName)
    {
        var preview = MinimalRawBuilder.CreateJpeg(150, 100);
        var path = CreateRawFile(fileName, preview, 150, 100);

        var bytes = await new RawPreviewImageDecoder().LoadDisplayBytesAsync(path);

        // No re-encode, so no quality loss: the same image data, only the JFIF header (first 20 bytes)
        // is replaced by an EXIF one.
        Assert.Equal(preview[20..], bytes[^(preview.Length - 20)..]);
    }

    [Fact]
    public async Task RawPreviewImageDecoder_WithReducedPreview_DevelopsFullResolution()
    {
        var path = CreateRawFile("sample.arw", MinimalRawBuilder.CreateJpeg(150, 100), 150, 100);

        var bytes = await new RawPreviewImageDecoder().LoadFullQualityBytesAsync(path);

        Assert.NotNull(bytes);
        Assert.Equal((600, 400, SKEncodedImageFormat.Jpeg), TestImages.Inspect(bytes));
    }

    [Fact]
    public async Task RawPreviewImageDecoder_WithFullSizePreview_HasNoSeparateFullQualityVersion()
    {
        var path = CreateRawFile("sample.arw", MinimalRawBuilder.CreateJpeg(592, 392), 592, 392);

        Assert.Null(await new RawPreviewImageDecoder().LoadFullQualityBytesAsync(path));
    }

    [Fact]
    public async Task RawPreviewImageDecoder_ForUnreadableFile_ThrowsInvalidDataException()
    {
        var path = Path.Combine(_root, "broken.arw");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4]);

        await Assert.ThrowsAsync<InvalidDataException>(() => new RawPreviewImageDecoder().LoadDisplayBytesAsync(path));
    }

    [Fact]
    public async Task RawPreviewImageDecoder_ForMissingFile_ThrowsFileNotFoundException()
    {
        var path = Path.Combine(_root, "missing.arw");

        await Assert.ThrowsAsync<FileNotFoundException>(() => new RawPreviewImageDecoder().LoadDisplayBytesAsync(path));
    }

    [Fact]
    public async Task RawThumbnailGenerator_ProducesResizedPng()
    {
        var path = CreateRawFile("sample.arw", MinimalRawBuilder.CreateJpeg(300, 150), 300, 150);

        var pngBytes = await new RawThumbnailGenerator().GenerateAsync(path);

        Assert.Equal((100, 50, SKEncodedImageFormat.Png), TestImages.Inspect(pngBytes));
    }

    [Fact]
    public async Task PortraitRaw_IsUprightInEveryStage()
    {
        var path = Path.Combine(_root, "portrait.arw");
        await File.WriteAllBytesAsync(path, MinimalRawBuilder.Build(600, 400, MinimalRawBuilder.CreateJpeg(150, 100), 150, 100, orientation: 6));
        var sut = new RawPreviewImageDecoder();

        using var preview = ImageCodec.Decode(await sut.LoadDisplayBytesAsync(path), maxSize: null);
        using var full = ImageCodec.Decode((await sut.LoadFullQualityBytesAsync(path))!, maxSize: null);
        var thumbnail = TestImages.Inspect(await new RawThumbnailGenerator().GenerateAsync(path));

        Assert.Equal((100, 150), (preview.Width, preview.Height));
        Assert.Equal((400, 600), (full.Width, full.Height));
        Assert.True(thumbnail.Height > thumbnail.Width);
    }
}
