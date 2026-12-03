using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Tests.TestDoubles;

/// <summary>An <see cref="ITrashService"/> that records requested paths instead of touching the real trash.</summary>
public sealed class FakeTrashService : ITrashService
{
    public List<string> TrashedPaths { get; } = [];

    /// <summary>When set, <see cref="MoveToTrashAsync"/> fails with this exception (e.g. the user cancelling the OS dialog).</summary>
    public Exception? ExceptionToThrow { get; set; }

    public Task MoveToTrashAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (ExceptionToThrow is not null)
        {
            return Task.FromException(ExceptionToThrow);
        }

        TrashedPaths.Add(filePath);
        return Task.CompletedTask;
    }
}
