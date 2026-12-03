namespace PhotoSorter.Core.Models;

/// <summary>
/// Which target an image was sorted to. The left target may be the trash (SoftwareDesign.md);
/// up/down are additional directions, each with a real folder only (no trash).
/// </summary>
/// <remarks>
/// <see cref="Persistence.DecisionDto.Action"/> serializes this enum by its numeric value (no
/// <c>JsonStringEnumConverter</c> is configured) - new members must always be appended at the
/// end, never inserted, or existing <c>.photosort</c> files' persisted decisions would be
/// silently reinterpreted as the wrong action on load.
/// </remarks>
public enum SortAction
{
    Left,
    Right,
    Up,
    Down,
}
