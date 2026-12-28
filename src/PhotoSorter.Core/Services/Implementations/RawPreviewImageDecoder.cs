using System.Threading;
using System.Threading.Tasks;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Core.Services.Implementations;

/// <summary>
/// Displays RAW files in two steps: the embedded preview JPEG right away (handed on as-is, no
/// re-encode), and - where the camera only embedded a reduced one - the fully developed sensor
/// data as the full-quality version.
/// </summary>
public sealed class RawPreviewImageDecoder : IImageDecoder
{
    public Task<byte[]> LoadDisplayBytesAsync(string filePath, CancellationToken cancellationToken = default) =>
        Task.Run(
            () => RawFileReader.ReadPreview(filePath) is { } preview
                ? ImageCodec.EnsureDisplayable(preview)
                : RawFileReader.Develop(filePath),
            cancellationToken);

    public Task<byte[]?> LoadFullQualityBytesAsync(string filePath, CancellationToken cancellationToken = default) =>
        Task.Run(
            () => RawFileReader.HasReducedPreview(filePath) ? RawFileReader.Develop(filePath) : null,
            cancellationToken);
}
