namespace PhotoSorter.Core.Localization;

/// <summary>
/// All user-facing texts of one language. Every property is <c>required</c>, so the compiler
/// rejects a language that lacks a text. Placeholders ({0}) are filled via <c>string.Format</c>.
/// </summary>
public sealed class UiTexts
{
    /// <summary>ISO 639-1 code, also the value stored in the settings file.</summary>
    public required string LanguageCode { get; init; }

    /// <summary>The language's own name, as shown in the language selection.</summary>
    public required string LanguageName { get; init; }

    // Toolbar
    public required string Source { get; init; }
    public required string SourceTip { get; init; }
    public required string ApplyButton { get; init; }
    public required string ApplyTip { get; init; }
    public required string HelpButton { get; init; }
    public required string HelpTip { get; init; }
    public required string SettingsButton { get; init; }
    public required string SettingsTip { get; init; }

    // Status bar
    public required string NoImageLoaded { get; init; }
    public required string ImagePosition { get; init; }
    public required string LeftCount { get; init; }
    public required string RightCount { get; init; }
    public required string OpenCount { get; init; }
    public required string ResetZoomTip { get; init; }

    // Image errors
    public required string FileNotFound { get; init; }
    public required string FileAccessDenied { get; init; }
    public required string ImageUnreadable { get; init; }
    public required string ThumbnailError { get; init; }

    // Applying decisions
    public required string SortingFinished { get; init; }
    public required string SortedImages { get; init; }
    public required string SkippedImages { get; init; }
    public required string Cancel { get; init; }
    public required string Apply { get; init; }
    public required string Done { get; init; }
    public required string MoveFailedTitle { get; init; }
    public required string FilesMoved { get; init; }
    public required string FilesFailed { get; init; }
    public required string NoTargetFolder { get; init; }
    public required string MoveCanceled { get; init; }

    // Help
    public required string Help { get; init; }
    public required string ShortcutsHeading { get; init; }
    public required string UndoAliasHint { get; init; }
    public required string ShortcutsSettingsHint { get; init; }

    // Settings
    public required string Settings { get; init; }
    public required string General { get; init; }
    public required string Appearance { get; init; }
    public required string DarkModeTip { get; init; }
    public required string Animations { get; init; }
    public required string RememberFolders { get; init; }
    public required string RememberFoldersInfo { get; init; }
    public required string TargetFolders { get; init; }
    public required string Left { get; init; }
    public required string Right { get; init; }
    public required string Up { get; init; }
    public required string Down { get; init; }
    public required string Change { get; init; }
    public required string Trash { get; init; }
    public required string ChooseFolder { get; init; }
    public required string NotSelected { get; init; }
    public required string ResetHotkeys { get; init; }
    public required string PressKey { get; init; }
    public required string HotkeyConflict { get; init; }
    public required string Close { get; init; }

    // Folder pickers
    public required string PickSourceFolder { get; init; }
    public required string PickLeftTarget { get; init; }
    public required string PickRightTarget { get; init; }
    public required string PickUpTarget { get; init; }
    public required string PickDownTarget { get; init; }

    // Hotkey actions
    public required string SortLeft { get; init; }
    public required string SortRight { get; init; }
    public required string SortUp { get; init; }
    public required string SortDown { get; init; }
    public required string PreviousImage { get; init; }
    public required string NextImage { get; init; }
    public required string Skip { get; init; }
    public required string Undo { get; init; }
    public required string ToggleFullscreen { get; init; }
    public required string ZoomIn { get; init; }
    public required string ZoomOut { get; init; }
    public required string ResetZoom { get; init; }

    public static UiTexts German { get; } = new()
    {
        LanguageCode = "de",
        LanguageName = "Deutsch",

        // Toolbar
        Source = "📁 Quelle",
        SourceTip = "Quellordner auswählen (rekursiv nach Bildern durchsucht)",
        ApplyButton = "✔ Anwenden",
        ApplyTip = "Alle Sortierentscheidungen anwenden (Dateien verschieben bzw. in den Papierkorb legen)",
        HelpButton = "❓ Hilfe",
        HelpTip = "Aktuelle Tastenkürzel anzeigen",
        SettingsButton = "⚙ Einstellungen",
        SettingsTip = "Hotkeys, Darstellung, Zielordner und Animationen anpassen",

        // Status bar
        NoImageLoaded = "Kein Bild geladen",
        ImagePosition = "Bild {0} / {1}",
        LeftCount = "Links: ",
        RightCount = "Rechts: ",
        OpenCount = "Offen: ",
        ResetZoomTip = "Zoom auf „Bild einpassen“ zurücksetzen",

        // Image errors
        FileNotFound = "Datei nicht gefunden: {0}",
        FileAccessDenied = "Kein Zugriff auf die Datei: {0}",
        ImageUnreadable = "Bild konnte nicht geladen werden (beschädigt oder nicht unterstütztes Format): {0}",
        ThumbnailError = "{0} (Bild konnte nicht geladen werden)",

        // Applying decisions
        SortingFinished = "Sortierung abgeschlossen",
        SortedImages = "Sortiert: {0} Bilder",
        SkippedImages = "Übersprungen: {0} Bilder",
        Cancel = "Abbrechen",
        Apply = "Anwenden",
        Done = "Fertig",
        MoveFailedTitle = "Fehler beim Verschieben",
        FilesMoved = "{0} Datei(en) erfolgreich verschoben.",
        FilesFailed = "{0} Datei(en) fehlgeschlagen:",
        NoTargetFolder = "Kein Zielordner ausgewählt.",
        MoveCanceled = "Abgebrochen.",

        // Help
        Help = "Hilfe",
        ShortcutsHeading = "Tastenkürzel:",
        UndoAliasHint = "Strg+Z: Rückgängig (zusätzlich zur oben gezeigten Taste)",
        ShortcutsSettingsHint = "Tastenkürzel lassen sich unter \"Einstellungen\" anpassen.",

        // Settings
        Settings = "Einstellungen",
        General = "Allgemein",
        Appearance = "Darstellung",
        DarkModeTip = "PhotoSorter verwendet ausschließlich Dark Mode - siehe docs/architecture-decisions.md, Punkt 5.",
        Animations = "Animationen",
        RememberFolders = "Ordner merken",
        RememberFoldersInfo = "Der zuletzt gewählte Quellordner sowie die vier Zielordner werden automatisch für die nächste Sitzung vorgeschlagen bzw. wiederhergestellt.",
        TargetFolders = "Zielordner",
        Left = "Links",
        Right = "Rechts",
        Up = "Oben",
        Down = "Unten",
        Change = "Ändern",
        Trash = "Papierkorb",
        ChooseFolder = "Ordner wählen...",
        NotSelected = "Nicht gewählt",
        ResetHotkeys = "Standardwerte",
        PressKey = "Drücke eine Taste...",
        HotkeyConflict = "Bereits belegt durch \"{0}\".",
        Close = "Schließen",

        // Folder pickers
        PickSourceFolder = "Quellordner auswählen",
        PickLeftTarget = "Linken Zielordner auswählen",
        PickRightTarget = "Rechten Zielordner auswählen",
        PickUpTarget = "Oberen Zielordner auswählen",
        PickDownTarget = "Unteren Zielordner auswählen",

        // Hotkey actions
        SortLeft = "Nach links sortieren",
        SortRight = "Nach rechts sortieren",
        SortUp = "Nach oben sortieren",
        SortDown = "Nach unten sortieren",
        PreviousImage = "Vorheriges Bild",
        NextImage = "Nächstes Bild",
        Skip = "Überspringen",
        Undo = "Rückgängig",
        ToggleFullscreen = "Vollbild umschalten",
        ZoomIn = "Vergrößern",
        ZoomOut = "Verkleinern",
        ResetZoom = "Zoom zurücksetzen",
    };

    public static UiTexts English { get; } = new()
    {
        LanguageCode = "en",
        LanguageName = "English",

        // Toolbar
        Source = "📁 Source",
        SourceTip = "Choose the source folder (searched recursively for images)",
        ApplyButton = "✔ Apply",
        ApplyTip = "Apply all sorting decisions (move files or put them in the trash)",
        HelpButton = "❓ Help",
        HelpTip = "Show the current keyboard shortcuts",
        SettingsButton = "⚙ Settings",
        SettingsTip = "Customize hotkeys, appearance, target folders and animations",

        // Status bar
        NoImageLoaded = "No image loaded",
        ImagePosition = "Image {0} / {1}",
        LeftCount = "Left: ",
        RightCount = "Right: ",
        OpenCount = "Remaining: ",
        ResetZoomTip = "Reset zoom to “Fit to window”",

        // Image errors
        FileNotFound = "File not found: {0}",
        FileAccessDenied = "No access to the file: {0}",
        ImageUnreadable = "The image could not be loaded (damaged or unsupported format): {0}",
        ThumbnailError = "{0} (image could not be loaded)",

        // Applying decisions
        SortingFinished = "Sorting finished",
        SortedImages = "Sorted images: {0}",
        SkippedImages = "Skipped images: {0}",
        Cancel = "Cancel",
        Apply = "Apply",
        Done = "Done",
        MoveFailedTitle = "Moving failed",
        FilesMoved = "{0} file(s) moved successfully.",
        FilesFailed = "{0} file(s) failed:",
        NoTargetFolder = "No target folder selected.",
        MoveCanceled = "Canceled.",

        // Help
        Help = "Help",
        ShortcutsHeading = "Keyboard shortcuts:",
        UndoAliasHint = "Ctrl+Z: Undo (in addition to the key shown above)",
        ShortcutsSettingsHint = "Keyboard shortcuts can be customized under \"Settings\".",

        // Settings
        Settings = "Settings",
        General = "General",
        Appearance = "Appearance",
        DarkModeTip = "PhotoSorter only has a dark mode - see docs/architecture-decisions.md, item 5.",
        Animations = "Animations",
        RememberFolders = "Remember folders",
        RememberFoldersInfo = "The last source folder is suggested again in the next session, and the four target folders are restored automatically.",
        TargetFolders = "Target folders",
        Left = "Left",
        Right = "Right",
        Up = "Up",
        Down = "Down",
        Change = "Change",
        Trash = "Trash",
        ChooseFolder = "Choose folder...",
        NotSelected = "Not selected",
        ResetHotkeys = "Defaults",
        PressKey = "Press a key...",
        HotkeyConflict = "Already used by \"{0}\".",
        Close = "Close",

        // Folder pickers
        PickSourceFolder = "Choose source folder",
        PickLeftTarget = "Choose left target folder",
        PickRightTarget = "Choose right target folder",
        PickUpTarget = "Choose up target folder",
        PickDownTarget = "Choose down target folder",

        // Hotkey actions
        SortLeft = "Sort left",
        SortRight = "Sort right",
        SortUp = "Sort up",
        SortDown = "Sort down",
        PreviousImage = "Previous image",
        NextImage = "Next image",
        Skip = "Skip",
        Undo = "Undo",
        ToggleFullscreen = "Toggle fullscreen",
        ZoomIn = "Zoom in",
        ZoomOut = "Zoom out",
        ResetZoom = "Reset zoom",
    };
}
