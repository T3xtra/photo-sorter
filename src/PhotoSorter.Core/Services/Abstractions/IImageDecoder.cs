using System.Threading;
using System.Threading.Tasks;

namespace PhotoSorter.Core.Services.Abstractions;

/// <summary>
/// Turns an image file into encoded bytes (JPEG, PNG, WebP, BMP or GIF) that Avalonia's
/// <c>Bitmap</c> decodes natively. Files already in such a format are passed through as-is
/// (only their header is validated), so the expensive full decode happens exactly once, in the
/// App, where it can decode straight to display size. Returning plain bytes (not an Avalonia
/// type) keeps Core UI-framework-free.
/// </summary>
public interface IImageDecoder
{
    Task<byte[]> LoadDisplayBytesAsync(string filePath, CancellationToken cancellationToken = default);
}
