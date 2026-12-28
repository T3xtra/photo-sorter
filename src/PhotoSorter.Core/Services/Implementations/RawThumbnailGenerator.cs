using System.Threading;
using System.Threading.Tasks;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Core.Services.Implementations;

/// <summary>Generates thumbnails for RAW files from their embedded preview (see <see cref="RawPreviewImageDecoder"/>).</summary>
public sealed class RawThumbnailGenerator : IThumbnailGenerator
{
    public Task<byte[]> GenerateAsync(string filePath, CancellationToken cancellationToken = default) =>
        Task.Run(
            () => ImageCodec.CreateThumbnailPng(
                RawFileReader.ReadPreview(filePath) ?? RawFileReader.Develop(filePath),
                StandardThumbnailGenerator.ThumbnailSize),
            cancellationToken);
}
