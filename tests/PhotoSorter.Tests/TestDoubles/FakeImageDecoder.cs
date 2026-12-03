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
}
