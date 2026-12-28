using System;
using System.IO;
using System.Threading.Tasks;
using PhotoSorter.Core.Services.Implementations;
using SkiaSharp;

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
        var jpegBytes = MinimalRawBuilder.CreateJpeg(150, 100);
        var path = Path.Combine(_root, "sample.arw");
        File.WriteAllBytes(path, MinimalRawBuilder.Build(600, 400, jpegBytes, 150, 100));

        var sut = new CompositeImageDecoder(new RawPreviewImageDecoder(), new StandardImageDecoder());

        var bytes = await sut.LoadDisplayBytesAsync(path);

        Assert.Equal((150, 100, SKEncodedImageFormat.Jpeg), TestImages.Inspect(bytes));
        Assert.NotNull(await sut.LoadFullQualityBytesAsync(path));
    }

    [Fact]
    public async Task LoadDisplayBytesAsync_ForStandardExtension_UsesStandardDecoder()
    {
        var path = Path.Combine(_root, "sample.png");
        TestImages.Write(path, 3, 2);

        var sut = new CompositeImageDecoder(new RawPreviewImageDecoder(), new StandardImageDecoder());

        var bytes = await sut.LoadDisplayBytesAsync(path);

        Assert.Equal(await File.ReadAllBytesAsync(path), bytes);
        Assert.Null(await sut.LoadFullQualityBytesAsync(path));
    }
}
