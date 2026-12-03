using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PhotoSorter.Core.Services.Implementations;

/// <summary>
/// Writes JSON so a crash or a concurrent save can never leave a truncated file behind: the
/// content goes to a temp file next to the target, which then replaces the target in one rename.
/// Writes are serialized, so overlapping saves (e.g. auto-save on every sort decision) neither
/// collide on the file lock nor finish out of order.
/// </summary>
internal static class AtomicJsonFile
{
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    public static async Task WriteAsync<T>(string filePath, T value, JsonSerializerOptions options, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = filePath + ".tmp";

        await WriteLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using (var stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(stream, value, options, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempPath, filePath, overwrite: true);
        }
        finally
        {
            WriteLock.Release();
        }
    }
}
