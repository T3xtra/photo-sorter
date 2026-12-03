using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PhotoSorter.Core.Models;

namespace PhotoSorter.Core.Services.Abstractions;

/// <summary>
/// Executes sort decisions as real file moves. Called only after explicit user confirmation
/// ("Nach Bestätigung: alle Verschiebeoperationen durchführen") - never during sorting itself.
/// Continues past individual failures ("Restliche Dateien weiter bearbeiten").
/// </summary>
public interface IFileMoveService
{
    /// <summary>
    /// Moves each decision to its target folder, looked up from <paramref name="targets"/> by
    /// <see cref="SortDecision.Action"/>. A direction missing from the dictionary (or mapped to
    /// null) is reported as an error ("Kein Zielordner ausgewählt.") rather than skipped silently.
    /// </summary>
    Task<FileMoveSummary> ApplyAsync(
        IReadOnlyList<SortDecision> decisions,
        IReadOnlyDictionary<SortAction, TargetFolder?> targets,
        CancellationToken cancellationToken = default);
}
