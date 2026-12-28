using System.IO;
using System.Threading;
using System.Threading.Tasks;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Core.Services.Implementations;

/// <summary><see cref="IImageDecoder"/> for every non-RAW format (see <see cref="ImageCodec.EnsureDisplayable"/>).</summary>
public sealed class StandardImageDecoder : IImageDecoder
{
    public async Task<byte[]> LoadDisplayBytesAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var bytes = await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return ImageCodec.EnsureDisplayable(bytes);
    }

    /// <summary>The display bytes already are the full image.</summary>
    public Task<byte[]?> LoadFullQualityBytesAsync(string filePath, CancellationToken cancellationToken = default) =>
        Task.FromResult<byte[]?>(null);
}
