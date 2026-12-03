using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Core.Services.Implementations;

/// <inheritdoc cref="IImageCache"/>
public sealed class ImageCache : IImageCache
{
    /// <summary>Caps parallel decodes so quick navigation can't pile up work competing with the current image.</summary>
    private const int MaxConcurrentDecodes = 2;

    private readonly IImageDecoder _decoder;
    private readonly ILogger<ImageCache> _logger;
    private readonly SemaphoreSlim _decodeSlots = new(MaxConcurrentDecodes);

    /// <summary>
    /// Holds the decode task rather than its result, so a request for an image that is still being
    /// preloaded awaits that same work instead of starting a second decode of the same file.
    /// </summary>
    private readonly Dictionary<string, Entry> _entries = new();

    private readonly object _lock = new();

    public ImageCache(IImageDecoder decoder, ILogger<ImageCache> logger)
    {
        _decoder = decoder;
        _logger = logger;
    }

    public Task<byte[]> GetAsync(string path, CancellationToken cancellationToken = default)
    {
        Entry entry;
        lock (_lock)
        {
            entry = GetOrStart(path);
        }

        // Cancelling only stops this caller's wait; the shared decode keeps running for others.
        return entry.Task.WaitAsync(cancellationToken);
    }

    public void UpdateWindow(IReadOnlyList<string> pathsToKeep)
    {
        var keep = new HashSet<string>(pathsToKeep);

        lock (_lock)
        {
            foreach (var key in _entries.Keys.Where(k => !keep.Contains(k)).ToList())
            {
                _entries[key].Cancellation.Cancel();
                _entries.Remove(key);
            }

            // In the given order: callers list the most important path (the current image) first,
            // so it gets the first decode slot.
            foreach (var path in pathsToKeep)
            {
                GetOrStart(path);
            }
        }
    }

    /// <remarks>Must be called while holding <see cref="_lock"/>.</remarks>
    private Entry GetOrStart(string path)
    {
        if (_entries.TryGetValue(path, out var existing))
        {
            return existing;
        }

        var cancellation = new CancellationTokenSource();
        var task = DecodeAsync(path, cancellation.Token);
        var entry = new Entry(task, cancellation);
        _entries[path] = entry;

        // Failed/cancelled decodes are not cached, so the image is retried next time it's needed
        // (e.g. a file that was only temporarily locked).
        task.ContinueWith(
            t => OnDecodeFailed(path, entry, t),
            CancellationToken.None,
            TaskContinuationOptions.NotOnRanToCompletion,
            TaskScheduler.Default);

        return entry;
    }

    private async Task<byte[]> DecodeAsync(string path, CancellationToken cancellationToken)
    {
        await _decodeSlots.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Task.Run: decoders may do synchronous IO/CPU work before their first await, and
            // GetAsync is called from the UI thread.
            return await Task.Run(() => _decoder.LoadDisplayBytesAsync(path, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _decodeSlots.Release();
        }
    }

    private void OnDecodeFailed(string path, Entry entry, Task<byte[]> task)
    {
        lock (_lock)
        {
            if (_entries.TryGetValue(path, out var current) && ReferenceEquals(current, entry))
            {
                _entries.Remove(path);
            }
        }

        if (task.Exception?.InnerException is { } ex)
        {
            _logger.LogWarning(ex, "Failed to decode {Path}.", path);
        }
    }

    private sealed record Entry(Task<byte[]> Task, CancellationTokenSource Cancellation);
}
