using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PhotoSorter.Core.Models;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Tests.TestDoubles;

/// <summary>An <see cref="IFileMoveService"/> that returns a fixed, pre-set result without touching the file system.</summary>
public sealed class FakeFileMoveService : IFileMoveService
{
    public FileMoveSummary Result { get; set; } = new();

    public IReadOnlyList<SortDecision>? LastDecisions { get; private set; }

    public IReadOnlyDictionary<SortAction, TargetFolder?>? LastTargets { get; private set; }

    public TargetFolder? LastLeftTarget => LastTargets?.GetValueOrDefault(SortAction.Left);

    public TargetFolder? LastRightTarget => LastTargets?.GetValueOrDefault(SortAction.Right);

    public int CallCount { get; private set; }

    public Task<FileMoveSummary> ApplyAsync(
        IReadOnlyList<SortDecision> decisions,
        IReadOnlyDictionary<SortAction, TargetFolder?> targets,
        CancellationToken cancellationToken = default)
    {
        CallCount++;
        LastDecisions = decisions;
        LastTargets = targets;
        return Task.FromResult(Result);
    }
}
