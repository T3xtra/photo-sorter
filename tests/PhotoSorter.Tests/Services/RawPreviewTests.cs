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

    private string CreateSyntheticRawFile(string fileName)
    {
        var jpegBytes = MinimalTiffBuilder.CreateMinimalJpegBytes();
        var tiffBytes = MinimalTiffBuilder.BuildMinimalRawTiffWithEmbeddedJpegPreview(jpegBytes);
        var path = Path.Combine(_root, fileName);
        File.WriteAllBytes(path, tiffBytes);
        return path;
    }

    [Fact]
    public void ExtractEmbeddedPreview_FindsTheEmbeddedJpegBytes()
    {
        var jpegBytes = MinimalTiffBuilder.CreateMinimalJpegBytes();
        var tiffBytes = MinimalTiffBuilder.BuildMinimalRawTiffWithEmbeddedJpegPreview(jpegBytes);
        var path = Path.Combine(_root, "sample.cr2");
        File.WriteAllBytes(path, tiffBytes);

        var extracted = RawPreviewReader.ExtractEmbeddedPreview(path);

        Assert.Equal(jpegBytes, extracted);
    }

    [Fact]
    public void ExtractEmbeddedPreview_WhenNoThumbnailPresent_Throws()
    {
        var path = Path.Combine(_root, "no-preview.cr2");
        // A file MetadataExtractor can't parse as TIFF at all - no ExifThumbnailDirectory possible.
        File.WriteAllBytes(path, [1, 2, 3, 4]);

        Assert.Throws<NotSupportedException>(() => RawPreviewReader.ExtractEmbeddedPreview(path));
    }

    [Fact]
    public async Task RawPreviewImageDecoder_ReturnsEmbeddedJpegUnchanged()
    {
        var path = CreateSyntheticRawFile("sample.nef");
        var sut = new RawPreviewImageDecoder();

        var bytes = await sut.LoadDisplayBytesAsync(path);

        // No re-encode: the embedded preview is already displayable (the old PNG round trip cost seconds per image).
        Assert.Equal(MinimalTiffBuilder.CreateMinimalJpegBytes(), bytes);
    }

    [Fact]
    public async Task RawThumbnailGenerator_ProducesResizedPng()
    {
        var path = CreateSyntheticRawFile("sample.arw");
        var sut = new RawThumbnailGenerator();

        var pngBytes = await sut.GenerateAsync(path);

        var (width, height, format) = TestImages.Inspect(pngBytes);
        Assert.True(width <= 100 && height <= 100);
        Assert.Equal(SKEncodedImageFormat.Png, format);
    }
}
