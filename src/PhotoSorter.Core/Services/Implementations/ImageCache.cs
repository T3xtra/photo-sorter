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
    /// Developing a RAW file takes about a second and some 100 MB, so
    /// this scales with the machine instead of slowing down a small one.
    /// </summary>
    private static readonly int MaxFullQualityWorkers = Math.Clamp(Environment.ProcessorCount / 4, 1, 3);

    /// <summary>Paths to load in full quality, most important first; guarded by <see cref="_lock"/>.</summary>
    private List<string> _fullQualityOrder = [];

    private int _fullQualityWorkers;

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

    public Task<byte[]?> GetFullQualityAsync(string path, CancellationToken cancellationToken = default)
    {
        Task<byte[]?> task;
        lock (_lock)
        {
            var entry = GetOrStart(path);

            // Failures are not cached, so the image is retried like a failed preview.
            if (entry.FullQuality.Task.IsFaulted)
            {
                entry.FullQuality = Entry.NewCompletionSource();
                entry.FullQualityStarted = false;
            }

            _fullQualityOrder.Remove(path);
            _fullQualityOrder.Insert(0, path);
            StartFullQualityWorkers();
            task = entry.FullQuality.Task;
        }

        return task.WaitAsync(cancellationToken);
    }

    public void UpdateWindow(IReadOnlyList<string> pathsToKeep)
    {
        var keep = new HashSet<string>(pathsToKeep);

        lock (_lock)
        {
            foreach (var key in _entries.Keys.Where(k => !keep.Contains(k)).ToList())
            {
                _entries[key].Cancellation.Cancel();
                _entries[key].FullQuality.TrySetCanceled();
                _entries.Remove(key);
            }

            // In the given order: callers list the most important path (the current image) first,
            // so it gets the first decode slot.
            foreach (var path in pathsToKeep)
            {
                GetOrStart(path);
            }

            _fullQualityOrder = [.. pathsToKeep];
            StartFullQualityWorkers();
        }
    }

    /// <remarks>Must be called while holding <see cref="_lock"/>.</remarks>
    private void StartFullQualityWorkers()
    {
        for (; _fullQualityWorkers < MaxFullQualityWorkers; _fullQualityWorkers++)
        {
            _ = Task.Run(LoadFullQualityImagesAsync);
        }
    }

    /// <summary>
    /// Loads pending full-quality images until none is left. Picks the most important one anew each
    /// time (rather than queueing), so navigating immediately reprioritizes the work.
    /// </summary>
    private async Task LoadFullQualityImagesAsync()
    {
        while (true)
        {
            string? path;
            Entry entry;
            lock (_lock)
            {
                path = _fullQualityOrder.Find(p => _entries.TryGetValue(p, out var e) && !e.FullQualityStarted);
                if (path is null)
                {
                    _fullQualityWorkers--;
                    return;
                }

                entry = _entries[path];
                entry.FullQualityStarted = true;
            }

            try
            {
                var bytes = await _decoder.LoadFullQualityBytesAsync(path, entry.Cancellation.Token).ConfigureAwait(false);
                entry.FullQuality.TrySetResult(bytes);
            }
            catch (OperationCanceledException)
            {
                entry.FullQuality.TrySetCanceled();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load {Path} in full quality.", path);
                entry.FullQuality.TrySetException(ex);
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

    private sealed record Entry(Task<byte[]> Task, CancellationTokenSource Cancellation)
    {
        /// <summary>Completed by a worker (see <see cref="LoadFullQualityImagesAsync"/>); replaced only while holding <see cref="_lock"/>.</summary>
        public TaskCompletionSource<byte[]?> FullQuality { get; set; } = NewCompletionSource();

        public bool FullQualityStarted { get; set; }

        /// <summary>Asynchronous continuations keep callers' code off the workers and out of <see cref="_lock"/>.</summary>
        public static TaskCompletionSource<byte[]?> NewCompletionSource() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
