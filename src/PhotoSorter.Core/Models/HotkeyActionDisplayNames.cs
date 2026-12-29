using System.Collections.Generic;
using System.Linq;
using PhotoSorter.Core.Localization;

namespace PhotoSorter.Core.Models;

/// <summary>
/// Display names in the current language for each <see cref="HotkeyAction"/>, in the order shown in both the
/// Hotkeys settings section (<c>SettingsViewModel</c>) and the "Hilfe" shortcuts overview
/// (<c>ToolbarViewModel</c>) - kept in one place so the two never drift apart.
/// </summary>
public static class HotkeyActionDisplayNames
{
    public static IReadOnlyList<(HotkeyAction Action, string DisplayName)> Ordered =>
    [
        (HotkeyAction.SortLeft, Localizer.Instance.Texts.SortLeft),
        (HotkeyAction.SortRight, Localizer.Instance.Texts.SortRight),
        (HotkeyAction.SortUp, Localizer.Instance.Texts.SortUp),
        (HotkeyAction.SortDown, Localizer.Instance.Texts.SortDown),
        (HotkeyAction.PreviousImage, Localizer.Instance.Texts.PreviousImage),
        (HotkeyAction.NextImage, Localizer.Instance.Texts.NextImage),
        (HotkeyAction.Skip, Localizer.Instance.Texts.Skip),
        (HotkeyAction.Undo, Localizer.Instance.Texts.Undo),
        (HotkeyAction.ToggleFullscreen, Localizer.Instance.Texts.ToggleFullscreen),
        (HotkeyAction.ZoomIn, Localizer.Instance.Texts.ZoomIn),
        (HotkeyAction.ZoomOut, Localizer.Instance.Texts.ZoomOut),
        (HotkeyAction.ResetZoom, Localizer.Instance.Texts.ResetZoom),
    ];

    public static string For(HotkeyAction action) => Ordered.First(entry => entry.Action == action).DisplayName;
}
