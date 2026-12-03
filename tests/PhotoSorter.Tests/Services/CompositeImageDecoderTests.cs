using System;
using System.IO;
using System.Threading.Tasks;
using PhotoSorter.Core.Services.Implementations;

namespace PhotoSorter.Tests.Services;

public sealed class CompositeImageDecoderTests : IDisposable
{
    private readonly string _root;

    public CompositeImageDecoderTests()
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

    [Fact]
    public async Task LoadDisplayBytesAsync_ForRawExtension_UsesRawPreviewDecoder()
    {
        var jpegBytes = MinimalTiffBuilder.CreateMinimalJpegBytes();
        var tiffBytes = MinimalTiffBuilder.BuildMinimalRawTiffWithEmbeddedJpegPreview(jpegBytes);
        var path = Path.Combine(_root, "sample.cr2");
        File.WriteAllBytes(path, tiffBytes);

        var sut = new CompositeImageDecoder(new RawPreviewImageDecoder(), new StandardImageDecoder());

        // This synthetic file has no real TIFF pixel-strip tags, so a direct TIFF decode
        // (the non-RAW path) would fail; succeeding proves the RAW preview-extraction path ran.
        var bytes = await sut.LoadDisplayBytesAsync(path);

        Assert.Equal(MinimalTiffBuilder.CreateMinimalJpegBytes(), bytes);
    }

    [Fact]
    public async Task LoadDisplayBytesAsync_ForStandardExtension_UsesStandardDecoder()
    {
        var path = Path.Combine(_root, "sample.png");
        TestImages.Write(path, 3, 2);

        var sut = new CompositeImageDecoder(new RawPreviewImageDecoder(), new StandardImageDecoder());

        var bytes = await sut.LoadDisplayBytesAsync(path);

        Assert.Equal(await File.ReadAllBytesAsync(path), bytes);
    }
}
