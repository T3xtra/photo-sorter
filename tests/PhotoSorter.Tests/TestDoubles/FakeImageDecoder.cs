using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Tests.TestDoubles;

/// <summary>An <see cref="IImageDecoder"/> that returns a fixed byte array per requested path.</summary>
public sealed class FakeImageDecoder : IImageDecoder
{
    private readonly List<string> _requestedPaths = [];

    public byte[] Result { get; set; } = [1, 2, 3];

    /// <summary>When set, every decode waits for this to complete (or for its cancellation) before returning <see cref="Result"/>.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>Snapshot; decodes run concurrently on the thread pool, so the backing list is locked.</summary>
    public List<string> RequestedPaths
    {
        get { lock (_requestedPaths) { return [.. _requestedPaths]; } }
    }

    public List<CancellationToken> Tokens { get; } = [];

    public void ClearRequests()
    {
        lock (_requestedPaths)
        {
            _requestedPaths.Clear();
        }
    }

    public async Task<byte[]> LoadDisplayBytesAsync(string filePath, CancellationToken cancellationToken = default)
    {
        lock (_requestedPaths)
        {
            _requestedPaths.Add(filePath);
            Tokens.Add(cancellationToken);
        }

        if (Gate is not null)
        {
            await Gate.Task.WaitAsync(cancellationToken);
        }

        return Result;
    }

    public byte[]? FullQualityResult { get; set; }

    /// <summary>When set, full-quality loads wait for this to complete.</summary>
    public TaskCompletionSource? FullQualityGate { get; set; }

    public Exception? FullQualityExceptionToThrow { get; set; }

    /// <summary>In the order the loads were started.</summary>
    public ConcurrentQueue<string> FullQualityRequests { get; } = [];

    public async Task<byte[]?> LoadFullQualityBytesAsync(string filePath, CancellationToken cancellationToken = default)
    {
        FullQualityRequests.Enqueue(filePath);
        if (FullQualityGate is not null)
        {
            await FullQualityGate.Task.WaitAsync(cancellationToken);
        }

        return FullQualityExceptionToThrow is null ? FullQualityResult : throw FullQualityExceptionToThrow;
    }
}
