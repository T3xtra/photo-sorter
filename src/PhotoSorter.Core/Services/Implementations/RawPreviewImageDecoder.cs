using System.Threading;
using System.Threading.Tasks;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Core.Services.Implementations;

/// <summary>
/// Displays RAW files (CR2/CR3, NEF, ARW, RAF, DNG, ORF, RW2) via their embedded preview JPEG
/// rather than full demosaicing ("RAW-Dateien sollen mindestens über das eingebettete Preview
/// angezeigt werden", SoftwareDesign.md). Most camera RAW formats are TIFF-based containers that
/// carry a preview JPEG alongside the sensor data. The preview bytes are handed on as-is - no
/// re-encode - so the rest of the app never needs to know a RAW file was involved.
/// </summary>
public sealed class RawPreviewImageDecoder : IImageDecoder
{
    public Task<byte[]> LoadDisplayBytesAsync(string filePath, CancellationToken cancellationToken = default) =>
        Task.Run(
            () => ImageCodec.EnsureDisplayable(RawPreviewReader.ExtractEmbeddedPreview(filePath)),
            cancellationToken);
}
