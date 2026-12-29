using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using PhotoSorter.Core.Localization;
using PhotoSorter.Core.Models;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Core.Services.Implementations;

/// <inheritdoc cref="IFileMoveService"/>
public sealed class FileMoveService : IFileMoveService
{
    private readonly ITrashService _trashService;
    private readonly ILogger<FileMoveService> _logger;

    public FileMoveService(ITrashService trashService, ILogger<FileMoveService> logger)
    {
        _trashService = trashService;
        _logger = logger;
    }

    public async Task<FileMoveSummary> ApplyAsync(
        IReadOnlyList<SortDecision> decisions,
        IReadOnlyDictionary<SortAction, TargetFolder?> targets,
        CancellationToken cancellationToken = default)
    {
        var succeeded = new List<ImageFile>();
        var errors = new List<FileMoveError>();

        foreach (var decision in decisions)
        {
            // Stop, but still report what was already moved: the caller must drop those images
            // from the project, or project and disk get out of sync.
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            var target = targets.GetValueOrDefault(decision.Action);
            if (target is null)
            {
                errors.Add(new FileMoveError(decision.Image, Localizer.Instance.Texts.NoTargetFolder));
                continue;
            }

            try
            {
                await MoveOneAsync(decision.Image.FullPath, target, cancellationToken).ConfigureAwait(false);
                succeeded.Add(decision.Image);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Any per-file failure (including e.g. the user cancelling the Windows Recycle Bin
                // dialog, which surfaces as OperationCanceledException) must not abort the whole
                // run - otherwise files moved so far would never be reported as moved.
                _logger.LogError(ex, "Failed to move {Path}.", decision.Image.FullPath);
                errors.Add(new FileMoveError(decision.Image, ex is OperationCanceledException ? Localizer.Instance.Texts.MoveCanceled : ex.Message));
            }
        }

        _logger.LogInformation("Apply finished: {Succeeded} succeeded, {Failed} failed.", succeeded.Count, errors.Count);

        return new FileMoveSummary { SucceededImages = succeeded, Errors = errors };
    }

    private async Task MoveOneAsync(string sourcePath, TargetFolder target, CancellationToken cancellationToken)
    {
        if (!File.Exists(sourcePath))
        {
            throw new IOException(string.Format(Localizer.Instance.Texts.FileNotFound, sourcePath));
        }

        if (target.IsTrash)
        {
            await _trashService.MoveToTrashAsync(sourcePath, cancellationToken).ConfigureAwait(false);
            return;
        }

        Directory.CreateDirectory(target.Path!);
        var destinationPath = EnsureUniqueDestination(Path.Combine(target.Path!, Path.GetFileName(sourcePath)));

        await Task.Run(() => File.Move(sourcePath, destinationPath), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Avoids silently overwriting an existing file with the same name at the target.</summary>
    private static string EnsureUniqueDestination(string destinationPath)
    {
        if (!File.Exists(destinationPath))
        {
            return destinationPath;
        }

        var directory = Path.GetDirectoryName(destinationPath)!;
        var nameWithoutExtension = Path.GetFileNameWithoutExtension(destinationPath);
        var extension = Path.GetExtension(destinationPath);

        for (var i = 1; ; i++)
        {
            var candidate = Path.Combine(directory, $"{nameWithoutExtension} ({i}){extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }
    }
}
