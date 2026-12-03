using System.IO;
using System.Threading;
using System.Threading.Tasks;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Core.Services.Implementations;

/// <inheritdoc cref="IThumbnailGenerator"/>
public sealed class StandardThumbnailGenerator : IThumbnailGenerator
{
    /// <summary>Matches the "ca. 100 x 100 Pixel" thumbnail size from UI-Design.md.</summary>
    internal const int ThumbnailSize = 100;

    public async Task<byte[]> GenerateAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var bytes = await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false);
        return await Task.Run(() => ImageCodec.CreateThumbnailPng(bytes, ThumbnailSize), cancellationToken).ConfigureAwait(false);
    }
}
