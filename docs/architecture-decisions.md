# Architecture decisions

This document records decisions that deviate from the specification documents
(`PhotoSorter – Software Design Document.pdf`, `PhotoSorter – UI & UX Design.pdf`,
`PhotoSorter Entwicklungsplan.pdf`) or make them more concrete where the
documents were underspecified or contradictory.

## 1. Mouse pan button: middle instead of left mouse button

**Contradiction:** The Software Design Document says "Drag with the left mouse
button → move image" (pan). The UI & UX Design document says "Middle mouse
button → pan". Both documents additionally provide for an optional feature in
which the image can be dragged left/right with the mouse to sort it
(drag-to-sort), which would collide with "left mouse button = pan".

**Decision:** Middle mouse button = pan (following UI-Design.md). The left
mouse button stays free for the optional drag-to-sort feature.
**Addendum (#39):** In manual zoom, the left mouse button pans as well -
trackpads and the Magic Mouse have no middle button, and drag-to-sort only
concerns the fitted image.

**Status:** Confirmed by the user ("do it the way you think is best").
Final. Easy to revise if needed (only affects the mouse event wiring in
`ImageViewerViewModel` or the associated view).

## 2. Project structure: Core/App/Tests instead of a single project

The Software Design Document describes Models/Services/ViewModels/Views as
logical layers but makes no requirement about the physical project layout.

**Decision:** Three projects:

- `PhotoSorter.Core` — models, service interfaces and implementations,
  ViewModels. Does not know Avalonia (except for pure data types, should they
  be needed later), and is therefore fully unit-testable without a UI runtime.
- `PhotoSorter.App` — Avalonia views, composition root (`Program.cs`,
  `App.axaml.cs`), dark theme/styling, platform-specific service
  implementations (e.g. later the trash service).
- `PhotoSorter.Tests` — xUnit tests, references `Core` (and, since the headless
  window tests, also `App`).

**Reasoning:** Fulfils the requirement "no business logic in views"
structurally (ViewModels cannot even reference UI types from Avalonia without
Core gaining a dependency on Avalonia.Desktop) and makes ViewModels testable
without a UI test host (requirement: "Cover every new function with unit
tests").

## 3. Image decoding via a custom `IImageDecoder` abstraction

Introduced in phase 3/4, documented here in advance because it is a
fundamental extensibility decision: instead of relying directly on Avalonia's
platform-dependent image codecs, a backend implementation (initially
`SixLabors.ImageSharp`) decodes all mandatory formats (jpg/png/bmp/tif/webp)
uniformly on all platforms. RAW and HEIC support (optional according to the
SDD) will be added later as additional `IImageDecoder` implementations,
selected by file extension, without changing existing code. This is the same
extension point that can also be used for the plugin system mentioned in the
development plan (version 2.x).

## 4. Settings: custom `ISettingsService` instead of `IConfiguration`/`IOptions`

The usual .NET `Microsoft.Extensions.Configuration`/`IOptions` pattern is
designed for immutable configuration read at startup. PhotoSorter's settings
(window size, folders, hotkeys, zoom behavior, animations) can change at
runtime and must be written back on exit. For this there is a simple
`ISettingsService` with `LoadAsync`/`SaveAsync` and JSON persistence, which
matches the requirement "Settings: store as JSON" more directly and without an
unnecessary additional dependency.

## 5. Dark mode is fixed, no light mode toggle

UI-Design.md: "Dark Mode: default." and "dark design" as a point of the design
philosophy. No light theme toggle is planned in the settings as long as the
specification does not require an explicit switch.
`RequestedThemeVariant` is fixed to `Dark`.

## 6. .NET version and core packages

- **.NET 10 (LTS)** instead of the newest .NET version, because PhotoSorter is
  a long-lived desktop tool and LTS support takes priority over the newest
  language features. (Originally .NET 8; after its end of support on
  November 10, 2026 switched to .NET 10, SDK pinned via `global.json`.
  Microsoft.Extensions.* stays on 10.x to match.)
- **Avalonia UI 11.x/12.x**, **CommunityToolkit.Mvvm** (source generator MVVM,
  less boilerplate than manual `INotifyPropertyChanged`).
- **Microsoft.Extensions.DependencyInjection** for DI,
  **Microsoft.Extensions.Logging** + **Serilog** (console + rolling file
  under `%AppData%/PhotoSorter/logs`) for logging.
- **xUnit** for tests.

## 7. No permanent `dotnet` PATH setup in the user's shell

For development, the .NET SDK was installed to `~/.dotnet` without root
privileges. Deliberately, **no** shell configuration file
(`.zshrc`/`.zprofile`) was permanently modified, since that would be a
persistent system change without explicit approval. Anyone who also wants to
use `dotnet` interactively in the terminal has to set up
`export PATH="$HOME/.dotnet:$PATH"` permanently themselves.

## 8. `ConfigureAwait(false)` mandatory in `PhotoSorter.Core`

**Bug found (phase 2):** `App.axaml.cs` loads/saves settings synchronously via
`settingsService.LoadAsync().GetAwaiter().GetResult()` (necessary because at
startup there is no window yet on which one could `await` normally, and
Avalonia's `OnFrameworkInitializationCompleted` has no async signature).
Without `ConfigureAwait(false)` in `JsonSettingsService`, the continuation
after the inner `await` tries to return to the `SynchronizationContext`
captured by the caller (Avalonia's UI thread), which is exactly the thread
that is currently blocking while waiting for the result. This is a classic
sync-over-async deadlock. It did not occur on every start because the
synchronous fast path ("file does not exist") never deadlocks: only once a
`settings.json` already existed (e.g. after a previous run) did the app hang
at startup.

**Fix:** All `await`s in `JsonSettingsService.LoadAsync`/`SaveAsync` now use
`ConfigureAwait(false)`. This is the standard rule for all `async` code in
`PhotoSorter.Core`: Core knows no UI and must not assume that a
`SynchronizationContext` is present or harmless. This rule applies to all
future services in Core (ProjectService, FileMoveService, ImageLoader etc.),
not only to settings.

**Regression tests:** `JsonSettingsServiceTests` contains two tests that call
`LoadAsync`/`SaveAsync` synchronously under a `SynchronizationContext` that
never executes posted continuations (`NonPumpingSynchronizationContext`).
Without `ConfigureAwait(false)` these tests would reliably hang (guarded by a
5-second timeout that makes the test fail instead of hanging the whole test
run).

## 9. Dialogs and UI thread marshaling as Core abstractions (`IFolderPickerService`, `IUiDispatcher`)

**Problem:** Folder selection needs a native dialog bound to a window
(Avalonia's `IStorageProvider`). That is unavoidably UI framework code and,
per the requirement, must not go into a ViewModel. At the same time, the
recursive folder scan (potentially thousands of files) deliberately runs
asynchronously in the background (`ConfigureAwait(false)`, see item 8) and
reports its result via `IProjectService.ProjectChanged`, so this event can be
raised from a thread pool thread instead of the UI thread.

**Decision:** Both problems are declared as interfaces in
`PhotoSorter.Core.Services.Abstractions`
(`IFolderPickerService`, `IUiDispatcher`), but **not** implemented in Core.
The concrete Avalonia implementations
(`AvaloniaFolderPickerService`, `AvaloniaUiDispatcher`) live in
`PhotoSorter.App` and are wired in there via a separate
`AddPhotoSorterApp()` registration. ViewModels that react to Core events
explicitly marshal their update to the UI thread via `IUiDispatcher.Post(...)`.

**Reasoning:** This keeps `PhotoSorter.Core` completely free of Avalonia
references (not even the base package), and the ViewModel reaction logic
remains testable with a synchronous test double (`ImmediateUiDispatcher`)
without a real UI thread. A `Dispatcher.UIThread.Post(...)` call directly in
an xUnit test would in most cases never be executed, because outside a running
Avalonia application nobody processes the dispatcher queue.

## 10. `SixLabors.ImageSharp` pinned to version 3.1.x (last Apache-2.0 version)

> **Superseded by #38:** ImageSharp was completely replaced by SkiaSharp + LibTiff.NET.

**Problem:** According to a spike test (console test project,
`new Bitmap(stream)` without `AppBuilder` initialization), Avalonia's `Bitmap`
class cannot be constructed without a running Avalonia application
(`InvalidOperationException: Unable to
locate 'Avalonia.Platform.IPlatformRenderInterface'`). This confirms item 3:
Core needs its own decoder that returns plain bytes instead of an Avalonia
type (`IImageDecoder.DecodeToPngAsync` → PNG bytes; the app layer converts
them into a `Bitmap` via `PngBytesToBitmapConverter`).

**License problem:** `SixLabors.ImageSharp` version 4.0.0 (current on NuGet)
requires a commercial license key at build time
("No Six Labors license found... obtain a license from
sixlabors.com/pricing"). The project therefore stays on **version 3.1.x**
(last tested: 3.1.12), the last major version under the Apache-2.0 license
before the license change. 3.1.5 still had known security vulnerabilities
(NU1902/NU1903); 3.1.12 fixes them.

**Consequence for later phases:** A NuGet update to `SixLabors.ImageSharp`
5.x/6.x etc. must not be done unchecked: first check the license terms of the
respective version. The dependency is fully encapsulated behind
`IImageDecoder`, so switching to another library (e.g. SkiaSharp directly or
Magick.NET) would only affect `ImageSharpImageDecoder`.

## 11. The current position (`CurrentIndex`) lives in `IProjectService`, not in `ImageViewerViewModel`

The SDD explicitly lists "current position" as part of the `Project` model
(persisted in the `.photosort` project file, phase 10). Since
`StatusBarViewModel` (display "Bild x / y" (Image x / y)) as well as
`ImageViewerViewModel` (which image is shown) and later
`ThumbnailBarViewModel` (phase 5, which thumbnail is highlighted) all need to
know the same position, `IProjectService` holds it centrally (`CurrentIndex`,
`MoveNext()`, `MovePrevious()`, event `CurrentIndexChanged`) instead of
duplicating it in a single ViewModel. This avoids index sync bugs between
ViewModels and fits the SDD's own data modelling: in phase 10, `CurrentIndex`
is simply included in the project file without these services having to be
restructured.

## 12. Interim arrow key navigation (up/down) before phase 7

Phase 4 ("Image display: next/previous image") comes before phase 7
("Hotkeys ... configurable"). So that navigation is nevertheless already
usable and manually verifiable in the running application,
`MainWindow.axaml.cs` already reacts, hard-coded, to arrow up/down (calls
`ImageViewerViewModel.PreviousImageCommand`/`NextImageCommand`). This is
deliberately **only an intermediate step**:

- Only arrow up/down are handled (previous/next image). According to the SDD,
  arrow left/right are reserved for the sorting actions (phase 8) and remain
  unhandled until then, so as not to introduce behavior that would have to be
  removed again later.
- Phase 7 replaces this handler with the complete, configurable
  `HotkeyService`. The actual navigation logic (the commands in the ViewModel)
  stays unchanged; only the key mapping is switched from hard-coded to
  configurable.

## 13. "100 %" is `Stretch.None` + `ZoomFactor`, "Fit to window" is `Stretch.Uniform`

> **Implementation superseded by #39:** The meaning of `ZoomFactor` (1.0 = native pixel size) remains, but it is implemented via a render transform instead of `Stretch.None`.

For a truly pixel-exact "100 %" (SDD: "100 % view"), a single `ZoomFactor` on
an image that is always rendered with `Stretch="Uniform"` is not enough:
Uniform already scales automatically to the available area, so
"ZoomFactor = 1.0" would only mean "fit" there, not "1 image pixel = 1 screen
pixel". That is why `ZoomModeToStretchConverter` switches the `Stretch` of the
`Image` control depending on `ZoomMode`: `Uniform` for "fit" (no additional
transform needed), `None` for "Manual" (shows native pixel size; `ZoomFactor`
scales further from this 100 % baseline via the mouse wheel). The transition
from "fit" to "Manual" via the mouse wheel therefore deliberately jumps
straight to a 100 % baseline (not seamlessly from the fit scaling): the
ViewModel does not know the actual fit scaling (Avalonia's layout computes it
internally), and for testability/architecture reasons it should not have to
know it either.

## 14. `HotkeyChord.Key` as a string instead of `Avalonia.Input.Key`

`IHotkeyService` (Core) maps keys to strings (e.g. `"Left"`, `"OemPlus"`) that
deliberately correspond exactly to the names of the enum values of
`Avalonia.Input.Key`, instead of using the Avalonia type itself. Unlike with
`Bitmap` (item 10, needs a running app), using the plain `Key` enum would be
technically unproblematic. The decision is rather about consistent separation:
Core stays free of any Avalonia dependency, and the conversion
(`e.Key.ToString()` → `HotkeyChord`) remains a trivial one-liner in
`MainWindow.axaml.cs`. Persistence of the bindings in the JSON configuration
and the hotkey editor with conflict detection (UI-Design.md) follow in
phase 15; phase 7 delivers the configurable infrastructure including the
default bindings. `SortLeft`/`SortRight`/`Skip`/`Undo` already resolve
correctly but have no command behind them yet (phase 8/9): deliberately no
placeholder handler, simply no mapping yet in the dispatch of
`MainWindow.axaml.cs`.

## 15. `Project.Images` stays stable; "open" images are a derivation, not a separate list

For "images disappear from the list" (roadmap phase 8) and "already sorted
images disappear" (UI-Design.md, thumbnail bar) there were two options:
(a) actually remove decided images from `Project.Images`, or (b) keep
`Project.Images` as the stable original order and compute "open" merely as a
derivation (`!IsDecided(image)`).

**Decision:** (b). `Project.Images` is never modified after loading.
`IProjectService.CurrentIndex` now only navigates over open images
(`MoveNext`/`MovePrevious`/`RecordDecision` automatically skip already decided
ones), and `ThumbnailBarViewModel` removes decided entries only from its own
UI projection (`Thumbnails`), not from the model.

**Reasoning:** Phase 10 has to persist the original "order", and phase 9
(undo) has to be able to restore an undone decision at exactly its original
position. Both are trivial with a stable original list and error-prone with a
mutated list (index shift on every removal). `Project.IsDecided(ImageFile)`
uses reference equality (no `Equals` override on `ImageFile` needed), since
the same instances from `Images` also end up in `SortDecision.Image`.

## 16. Undo: "any number of steps" follows from the Decisions list; Ctrl+Z is a fixed additional alias

`IProjectService.Undo()` simply removes the last element from
`Project.Decisions` (`RemoveLastDecision`, already prepared in phase 8) and
jumps back to the restored position. Since `Decisions` is an ordinary list,
"any number of steps back" (roadmap phase 9) comes automatically, without a
separate history stack: each further call simply removes the next decision.

SoftwareDesign.md requires **two** keys for undo: "Backspace or Ctrl+Z".
However, `IHotkeyService` deliberately allows only one configurable key per
action (see item 14), and a second binding system just for this one case would
be disproportionate. Backspace remains the configurable `HotkeyAction.Undo`
binding; Ctrl+Z is additionally hard-wired in `MainWindow.axaml.cs` and always
active, independent of the configured undo key.

## 17. Project file: "settings" deliberately not persisted; automatic restore without crash detection

**"Settings" is deliberately missing:** The SDD also lists "settings" as
project file content. Currently `AppSettings` only contains the window size.
Storing a snapshot of it in every `.photosort` file would have no discernible
benefit (window size is global, not project-specific) and would only create an
unnecessary coupling between the project file format and the `AppSettings`
structure. As soon as project-relevant settings exist (e.g. individual hotkeys
per project, if that is ever wanted), `ProjectFileDto` can simply be extended
by a field.

**Automatic restore always, not only after a crash:** No distinction is made
between a clean exit and a crash (that would require a "clean shutdown"
marker, e.g. deleting the autosave file on `ShutdownRequested`). Instead, the
autosave file (`%AppData%/PhotoSorter/autosave.photosort`) is loaded on
**every** start, if present. For a sorting tool, "continue where you left off"
is the expected behavior in both cases (crash or normal exit): the
distinction would have had no practical benefit but would have meant
additional complexity and another source of errors. Verified: a damaged
autosave file leads to a log warning and an empty start state, not to a crash.

**Auto-save triggers:** Only `ProjectChanged` and `DecisionsChanged` trigger
an auto-save, not `CurrentIndexChanged`; otherwise pure navigation (arrow
keys) would write a file on every key press.

**ViewModel initialization improved:** During implementation it became
apparent that `ImageViewerViewModel` and `ThumbnailBarViewModel` (unlike
`StatusBarViewModel` since phase 3) only updated via events, not proactively
from the already existing `IProjectService` state in the constructor. With a
restore happening before their creation, this would have led to an empty image
area/an empty thumbnail bar although data is present. Both now also call their
update method once directly in the constructor, which is correct regardless of
the construction order.

## 18. Trash platform-dependent in one class; Linux/fallback deletes permanently

`PlatformTrashService` (Core) checks at runtime via
`RuntimeInformation.IsOSPlatform` instead of maintaining separate code
paths/projects per platform, which is exactly the pattern targeted by phase 1
for "macOS optional, without code changes". Windows uses the real trash via
`Microsoft.VisualBasic.FileIO.FileSystem` (available in the .NET SDK without
an additional package reference, but only works on Windows). macOS has no
built-in .NET API for this; here Finder is instructed via `osascript` to
delete the file (moves it to the trash). On all other platforms (Linux without
a trash helper), files are **deleted permanently** instead of silently being
left in place. This is explicitly documented so that the behavior does not
come as a surprise.

## 19. "Apply" really removes successfully moved images from `Project.Images`

Item 15 states that `Project.Images` stays stable during sorting (needed for
undo/order persistence). After a successful `IFileMoveService.ApplyAsync` call
this no longer holds: the source file no longer exists at its original path,
and an undo back to it would be pointless. Therefore
`IProjectService.RemoveAppliedImages(...)` permanently removes successfully
moved images from `Project.Images`/`Decisions` (`Project.RemoveImages`, really
mutating). Failed moves remain unchanged as open decisions so that they can be
retried. Since indices can shift in the process,
`ProjectService.RemoveAppliedImages` redetermines the new position of the
current image via reference equality instead of keeping the raw index.

**Deliberate simplification:** The completion dialog from UI-Design.md has a
third button "Projekt speichern" (Save project), in addition to Apply/Cancel.
Since the project is persisted continuously anyway through automatic saving
(phase 10), this button was left out of the current implementation. An
explicit "Save as" dialog with a self-chosen file name remains deferred, as
noted in item 10. The actual error display for failed move operations is
deliberately minimal (a simple message dialog with file name + error text). A
more detailed, reusable error handling UI is the subject of phase 16 ("Error
handling"), which is explicitly planned as a separate, later phase.

## 20. Swipe animation: timing in the ViewModel, interpolation declaratively in XAML

When sorting, `ImageViewerViewModel` sets `SwipeOffsetX`/`SwipeRotationAngle`/
`SwipeOpacity` to the "end state" values (far outside the visible area, slight
rotation, invisible) and then waits `~150 ms` (`Task.Delay`) before the actual
decision is stored via `RecordDecision` and the transform is reset. The actual
visual interpolation (the visible sliding) is handled by Avalonia itself via
`Transitions` on `TranslateTransform.X`, `RotateTransform.Angle` and `Opacity`
in `ImageViewerView.axaml`: the ViewModel only knows "when" these values
change, not "how" the transition looks. This separation keeps Core free of
rendering details and makes the sequencing (store the decision only AFTER the
animation) unit-testable (`ImageViewerSortingTests` checks both the mid-flight
state and the end state).

**Important bug fix during implementation:** Since `SortLeftCommand`/
`SortRightCommand` are now asynchronous (and take ~150 ms with animations
enabled), existing tests had to be changed from `.Execute(null)` to
`await ...ExecuteAsync(null)`, otherwise the decision would not yet be stored
at the time of the assertion.

**"Smooth transitions" for thumbnails:** Instead of building a fade-out
animation when removing sorted thumbnails (not trivial to implement in
Avalonia without extra effort), only a fade-**in** on first appearance was
deliberately implemented (`NullToOpacityConverter` + `Opacity` transition), so
the thumbnails no longer pop up abruptly once they have been generated in the
background. Removing sorted thumbnails remains instantaneous; that is a
deliberate simplification, not an oversight.

**Animations on/off:** `AppSettings.AnimationsEnabled` (default: on) is read
once when `ImageViewerViewModel` is created. The actual settings UI for
toggling it follows in phase 15; the underlying functionality (skipping the
animation when disabled) is already fully functional and tested.

## 21. Image cache: window limited by number of images, not by memory size

`IImageCache`/`ImageCache` keeps PNG-decoded bytes in memory for a window of
`current index ± 2` (5 images): more than the "previous/current/next" required
by SoftwareDesign.md, but limited enough that memory consumption does not grow
without bound with "several thousand images". On every position change,
`ImageViewerViewModel.UpdateCacheWindow` calls
`IImageCache.UpdateWindow(...)`, which removes everything outside the new
window and loads still missing images in the background (fire-and-forget,
errors are logged instead of blocking navigation).

**Deliberate simplification:** Limited by number of images (5 images), not by
actual memory size in bytes. A size-based limit would be more precise (a 45 MP
TIFF weighs considerably more than a small JPEG), but considerably more
complex to implement and test. The fixed window size is a reasonable
approximation for "balancing memory consumption and speed" and can, if needed,
later be expanded into a byte-exact limit without changing the `IImageCache`
interface towards the outside.

**Not tested empirically with thousands of images:** The architecture
(asynchronous scanning, limited parallel thumbnail generation from phase 5,
limited image cache window) is designed for large numbers of images, but in
this environment it could not be measured with actually thousands of images,
for lack of real test images and GUI interaction. A practical test with a
large, real photo collection is recommended.

## 22. RAW preview via `MetadataExtractor`; CR3 and RW2 with a known limitation

> Superseded by item 40.

**Library choice:** `MetadataExtractor` (Apache 2.0, pure .NET, no native
dependencies) reads the embedded preview JPEG from RAW files via
`ExifThumbnailDirectory` (tags `ThumbnailOffset`/`ThumbnailLength`). This
corresponds exactly to "RAW files shall be displayed at least via the embedded
preview" (SoftwareDesign.md): deliberately, there is NO demosaicing/full
decoding.

**Verified, not merely assumed:** Before implementation, source code analysis
of MetadataExtractor 2.9.3 and a synthetic test TIFF (see
`tests/.../MinimalTiffBuilder.cs`) were used to check whether
`TagThumbnailOffset` in TIFF-based files (which CR2/NEF/ARW/DNG/ORF are) is
actually an absolute file offset. Result: for all formats processed by
`TiffMetadataReader`, `ExifStartOffset = 0`, so the tag value is directly the
absolute offset — **confirmed**, not just suspected. This mechanism is now
secured by real regression tests (`RawPreviewTests`), not just by a one-off
spot check.

**Known gap — CR3 and RW2 do not work:**

- **CR3** (Canon, ISO-BMFF/MP4-like container): The embedded preview is
  located in `PRVW`/`THMB` boxes, which `MetadataExtractor` does not evaluate.
  There is no way to get at the preview bytes via this library's public API.
- **RW2** (Panasonic): The root IFD is parsed as `PanasonicRawIfd0Directory`
  instead of `ExifIfd0Directory`, so an `ExifThumbnailDirectory` is never
  created. The actual preview is in the proprietary tag `0x002e`, to which the
  library offers no public access.
- **CR2, NEF, ARW, DNG, ORF, RAF** demonstrably work (RAF is internally
  redirected to the JPEG/Exif path as soon as the embedded preview JPEG
  identifier is found in the first 512 bytes).

**Decision:** CR3 and RW2 nevertheless remain in `SupportedImageFormats.Raw`
(so the files are recognized/listed, not silently ignored), but
`RawPreviewReader` throws a `NotSupportedException` for them, which is caught
by the already existing error handling in
`ImageViewerViewModel`/`ThumbnailBarViewModel` (image stays empty, warning in
the log, no crashes, the remaining images continue to work — already built
that way in phase 4/5). This is more honest than either not recognizing
CR3/RW2 at all (files would be invisible to the user) or falsely claiming that
they are fully supported. Real CR3/RW2 support would require an additional,
format-specific library or manual container parsing.

## 23. "Ordner merken" (Remember folders): source folders only as a suggestion, target folders actually restored

`AppSettings` gets `LastSourceFolders`, `LastLeftTargetIsTrash`,
`LastLeftTargetPath` and `LastRightTargetPath`. These four values are
deliberately used in different ways, however, because they reflect different
usage patterns:

- **Source folders** typically change with every session (today the user sorts
  last week's camera import, tomorrow a different folder). `LastSourceFolders`
  is therefore only passed to `IFolderPickerService.PickFoldersAsync` as
  `SuggestedStartLocation`, so it opens the dialog at the last used location
  but does not force any selection.
- **Left/right target folders**, in contrast, are usually fixed "sort into
  this" folders (e.g. always "Keep" and always the trash) that stay the same
  across many sessions. They are therefore restored directly as active
  `Project` targets in `ToolbarViewModel`'s constructor
  (`RestoreRememberedTargets`), not merely as a dialog suggestion. Otherwise
  the user would have to select them again on every start even though they
  never change.
- A remembered target folder is only restored if `Directory.Exists(...)` is
  still true at startup (e.g. an external drive might not be connected).
  Otherwise the target would remain invisibly set to a path that no longer
  exists, and "Anwenden" (Apply) would only fail at the moment of moving, with
  a confusing error message. The trash (`LastLeftTargetIsTrash`) has no path
  and is restored without an existence check.
- For this, `IFolderPickerService.PickFoldersAsync`/`PickFolderAsync` got a
  new optional `suggestedStartLocation` parameter;
  `AvaloniaFolderPickerService` resolves it via
  `IStorageProvider.TryGetFolderFromPathAsync` and ignores it (`null`) if the
  folder no longer exists.

## 24. Hotkey editor: conflict detection instead of silent overwriting; `ISettingsDialogService` creates a fresh ViewModel per call

**Conflict detection:** Before every reassignment,
`HotkeyBindingViewModel.ApplyCapturedChord` checks via `IHotkeyService.Resolve`
whether the captured key combination is already assigned to another action. If
so, capturing stays active (`IsCapturing = true`) and a `ConflictMessage`
appears ("Bereits belegt durch ..." (Already assigned to ...)) instead of
silently invalidating the other action. This is more effort than simply
overwriting, but it prevents a subtle usability problem: without a warning, a
user could accidentally put e.g. "Rückgängig" (Undo) on a key already used for
"Vollbild" (Fullscreen), and in the end both actions would only be reachable in
roundabout ways.

**Capture mechanics:** Since converting a key press into a `HotkeyChord`
requires Avalonia's `Key` enum, this happens (as with `MainWindow.OnKeyDown`,
item 14) in the view code-behind (`SettingsWindow.OnKeyDown`), not in the
ViewModel. Pure modifier key presses (Ctrl/Shift/Alt on their own) are ignored
so that the user can, for example, hold Ctrl before pressing the actual key;
Escape cancels capturing.

**`ISettingsDialogService` constructs `SettingsViewModel` anew on every call**
(like `IApplyConfirmationDialogService`/`ApplyConfirmationViewModel`, item 9)
instead of registering it as a DI singleton. This guarantees that the window
reflects the current `IHotkeyService`/`ISettingsService` state every time it is
opened, and a window closed in the middle of capturing a key leaves no dangling
`IsCapturing` state that would be visible the next time it is opened.

**Live reactivity for "Animationen" (Animations):**
`ISettingsService.SettingsChanged` (new in this phase) allows already
constructed singletons such as `ImageViewerViewModel` to react immediately to a
change of `AnimationsEnabled`, without restarting the application. When the
option is toggled, the settings window calls `ISettingsService.SaveAsync()`,
which raises the event.

## 25. Error handling: `UnauthorizedAccessException` added systematically; central `RecoverableImageErrors` classification

While reviewing all existing `catch` clauses for Phase 16 (corrupt images,
missing files, access errors, project restoration), two systematic gaps stood
out. They are not hypothetical edge cases but can occur during perfectly normal
use:

**Gap 1 — `UnauthorizedAccessException` does not inherit from `IOException`:**
Until now, almost every existing error handler in the project caught only
`IOException` (e.g. `JsonSettingsService`, `JsonProjectFileSerializer`,
`ProjectService.AutoSaveAsync`, `ToolbarViewModel.SelectSourceFolderAsync`, as
well as image decoding). However, `UnauthorizedAccessException` derives
directly from `SystemException`, not from `IOException` - so a read-only file
or one locked by another program would simply have gone straight through this
error handling. All affected places were changed to
`ex is IOException or UnauthorizedAccessException` (or the correspondingly
extended variant).

**Gap 2 — `File.OpenRead`/`File.Create` was partly outside the `try` block:**
In `JsonSettingsService.LoadAsync` and `JsonProjectFileSerializer.LoadAsync`,
the call that actually opens the file came BEFORE the `try`, which only
protected the subsequent deserialization. Since `App.axaml.cs` calls
`settingsService.LoadAsync()` synchronously via `GetAwaiter().GetResult()`
before any window exists at all, an unreadable `settings.json` (e.g. a
permissions problem) would have crashed the whole application before the first
window was even built - the most severe "access error" imaginable. Both methods
were restructured so that opening the file itself is inside the `try`.
Regression tests reproducing this with
`File.SetUnixFileMode(..., UnixFileMode.None)` (`JsonSettingsServiceTests`,
`JsonProjectFileSerializerTests`) verify it - not just a claim, but a real test
case that is skipped depending on the platform (Windows: no reliable POSIX
permission model).

**`RecoverableImageErrors` (new, `internal`, Core):** The three places that
decode images in large numbers (`ImageCache.PreloadAsync`,
`ImageViewerViewModel.LoadCurrentImageAsync`,
`ThumbnailBarViewModel.GenerateThumbnailsAsync`) previously had identical but
independently maintained `catch` filters
(`IOException or NotSupportedException or UnknownImageFormatException`).
`SixLabors.ImageSharp.InvalidImageContentException` (real image corruption with
a recognized format - the core case of "corrupt images") was missing entirely,
since only the subclass `UnknownImageFormatException` (unknown format) was
covered. Both classes derive from the common base class `ImageFormatException`;
the new central helper `RecoverableImageErrors.IsRecoverable` checks against
this base class plus
`IOException`/`UnauthorizedAccessException`/`NotSupportedException` and is used
by all three places - extending the classification (e.g. by another RAW library
error case) now only has to be maintained in one place.

**Visible feedback instead of a silent empty area:** Previously, a load error
only set `CurrentImageBytes = null` and logged a warning - to the user this
looked like an empty or crashed view. Now `ImageViewerViewModel` additionally
sets `ImageLoadErrorMessage` (German, depending on the kind of error: "Datei
nicht gefunden" (File not found), "Kein Zugriff auf die Datei" (No access to
the file), or generally "beschädigt oder nicht unterstütztes Format" (corrupt
or unsupported format)), which `ImageViewerView` displays as centered text over
the (empty) image area - in line with "the image display is always central"
(SoftwareDesign.md). Likewise, `ThumbnailItemViewModel.HasError` gets a visible
⚠ overlay plus an adjusted tooltip in the thumbnail bar, instead of a broken
image simply looking "still loading" forever.

**`FolderScannerService`: one unreachable folder must not drag the others down
with it:** Until now, scanning several selected source folders ran in a shared
loop without per-folder protection - a single folder that had become
inaccessible in the meantime (permission change, external drive disconnected
during the scan) would have aborted the entire scan and also discarded the
images found in folders already scanned successfully. The scan of each folder
is now individually protected with `try`/`catch`; a failing folder is logged
and skipped, and the rest continues normally
(`FolderScannerServiceTests.ScanAsync_WhenOneFolderIsInaccessible_...`).

## 26. Polish: Unicode glyphs instead of an icon asset pipeline; "Hilfe" (Help) shows the real, current keyboard shortcuts

**Icons as Unicode glyphs instead of image assets:** For "icons" (roadmap
Phase 17), we deliberately did not introduce an icon library or asset pipeline
(e.g. SVG icons, an icon font package), but used existing Unicode symbols
directly as button prefixes (📁 Quelle (Source), ⬅ Links (Left), ➡ Rechts
(Right), ✔ Anwenden (Apply), ⚙ Einstellungen (Settings), ❓ Hilfe (Help)) -
exactly the pattern already established by the warning symbol for broken
thumbnails (⚠, Phase 16). This avoids additional dependencies and asset
management for a purely cosmetic effect, yet can be displayed without further
ado on every supported operating system (the Fluent font covers these symbols).
A later switch to drawn icons would only affect `ToolbarView.axaml`, no
ViewModels.

**"Hilfe" shows the actually current keyboard shortcuts, not a fixed list:**
Since hotkeys can be reassigned by the user as of Phase 15, a shortcut overview
hard-coded in the text could be wrong as soon as someone changes a key.
`ToolbarViewModel.ShowHelpCommand` therefore reads `IHotkeyService.Bindings` on
every invocation and builds the overview live - using the already existing
`IMessageDialogService` (no new window needed, see item 9). The German display
names per `HotkeyAction` were previously stored only privately in
`SettingsViewModel`; they were extracted into `HotkeyActionDisplayNames` (Core,
`Models`) so that the hotkey settings and the help overview are not maintained
independently of each other and thereby drift apart.

**`MainWindow` gets `MinWidth`/`MinHeight` (800×500):** Prevents the window
from being shrunk to a size at which toolbar, thumbnail bar and status bar no
longer have room next to each other in a meaningful way. The existing
persistence of `WindowWidth`/`WindowHeight` (Phase 1) is not affected -
Avalonia automatically clamps a saved size that is too small to the minimum at
startup, without `App.axaml.cs` having to check this itself.

**Optimizing animations - easing instead of linear interpolation:** The swipe
transitions (`ImageViewerView.axaml`) and thumbnail fade-in transitions
(`ThumbnailBarView.axaml`) previously had no explicit `Easing` setting
(Avalonia's default is linear). Swipe offset and rotation get `CubicEaseOut`,
both opacity transitions `QuadraticEaseOut` - as a result, the image "snaps"
out of the window noticeably less mechanically and thumbnails fade in more
softly, without changing the total duration (150 ms/200 ms). A pure XAML
change, no ViewModel adjustment needed, since timing (item 20) remains
unchanged in the ViewModel.

## 27. Version 1.0: `README.md` added in the root directory; "release" here means a verified release build, not a Git tag

**Cleaning up code / comments:** To wrap up, we specifically searched for
typical clean-up candidates - leftover `TODO`/`FIXME` markers, `Console.Write*`
debug output, commented-out dead code, empty `catch` blocks. None of these were
found; `Nullable`+`ImplicitUsings` have been active in both `.csproj` files
since Phase 1 and consistently yield 0 warnings, which has already enforced the
handling of unused usings and null safety problems continuously rather than
only at the end.

**Documentation:** `docs/README.md` (since Phase 1) only indexes the
architecture decisions; there was no entry point in the project root directory
for "what is this, how do I build/test/start it". The new `README.md` there
links to `TODO.md` (phase status) and `docs/architecture-decisions.md`
(reasoning) instead of duplicating their content.

**"Release" without Git history:** The project directory contains an
initialized Git repository without any commits (`git log` shows "No commits
yet") - so there is no existing history into which a "Version 1.0" tag in the
conventional sense could be placed, and creating the very first commit is a
decision reserved for the user (commits are only created here on explicit
request). "Release" was therefore interpreted as a quality checkpoint rather
than a version control action: in addition to the usual debug configuration,
`dotnet build`/`dotnet test` were also verified with `-c Release` (0
warnings/errors, 191/191 tests passing), and the `PhotoSorter.App` binary built
from it was started directly and shut down cleanly again - debug-only
verification would otherwise have hidden release-specific problems (e.g.
different optimization behavior) until an actual release.

## 28. Packaging: self-contained instead of framework-dependent; rolling `latest` release; Windows separate from `scripts/package.sh`

**Self-contained instead of framework-dependent:** `scripts/package.sh`
publishes with `--self-contained true`, without `PublishSingleFile` and without
trimming. Self-contained means larger packages (~45–75 MB per platform instead
of a few MB), but nobody who just wants to "try out" the app should have to
install a matching .NET runtime first. `PublishSingleFile` was deliberately
left out because with Avalonia apps that have native dependencies (SkiaSharp)
it can lead to extraction problems at runtime; trimming was left out because
`JsonSettingsService`/`JsonProjectFileSerializer` use reflection-based
`System.Text.Json` serialization, which the trimmer could optimize into
breaking without additional annotations. A simple, copyable folder (or a
minimal `.app` bundle on macOS) is more robust than either.

**Minimal, unsigned macOS `.app` bundle:** For `osx-*`, `scripts/package.sh`
does not build a bare directory but
`PhotoSorter.app/Contents/{MacOS,Resources}` plus a static
`packaging/macos/Info.plist` (`CFBundleExecutable=PhotoSorter.App`, matching
the actual, unchanged binary name). This allows "right-click → Open" instead of
having to start a bare Unix binary in the terminal. Without code
signing/notarization (there is no Apple Developer certificate for that),
Gatekeeper warns on first launch – documented in `README.md`, not worked around
in software.

**Windows packaging does not go through `scripts/package.sh`:** On GitHub
`windows-latest` runners, neither `zip` nor a reliable `zip` in the bundled Git
Bash is available (confirmed: GitHub removed 7-Zip from the standard image,
`zip` never existed there). The Windows branch of the GitHub Action therefore
uses PowerShell's built-in `Compress-Archive` directly instead of forcing a
cross-platform Bash solution. Locally (`make package`/`make package-all`, run
on a Mac), on the other hand, the script simply treats `win-x64` like
`linux-x64` (`zip` is available there) – so the two code paths deliberately
differ between local build and CI, not out of inconsistency but because `make`
is a Unix tool anyway and the CI Windows environment has a different toolchain.

**Cross-RID publishing from a single machine works:**
`dotnet publish -r <rid> --self-contained true` downloads the matching runtime
pack for the target RID via NuGet, independently of the host operating system
and architecture (no AOT, no ReadyToRun, no ARM cross toolchain needed). This
allows `make package-all` to build all four platforms from a single Mac; the
GitHub Action still uses a runner matrix (one native environment per target
operating system) because the Windows branch needs PowerShell instead of Bash
anyway.

**Rolling `latest` release instead of a tag per push:** At the user's request,
the GitHub Action does not create a new tag per push but updates a single
release/tag `latest`. An important limitation of `softprops/action-gh-release`:
the action does NOT automatically move an already existing tag to the new
commit (`target_commitish` only takes effect on initial creation). Before every
re-creation, the workflow therefore explicitly deletes the old `latest` release
including its tag (`gh release delete latest --cleanup-tag --yes || true` – the
`|| true` makes the very first run without an existing release a no-op). A
`concurrency` guard at workflow level prevents two pushes in quick succession
from competing for the same tag at the same time.

## 29. The Windows package gets `PublishSingleFile` after all – deviating from item 28, but only there

Item 28 justifies doing without `PublishSingleFile` on all platforms with
possible native library extraction problems (SkiaSharp). In practice, however,
it turned out that without an `.app` bundle wrapper as on macOS, a plain
self-contained Windows publish leaves a folder with over 100 loose DLLs next to
the `.exe` – after extracting, a user cannot tell which file is supposed to be
started at all. Therefore **only the Windows branch** (in `scripts/package.sh`
for `win-*` and in the identical Windows job in
`.github/workflows/release.yml`) additionally gets
`-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
-p:DebugType=none`: this bundles all managed assemblies and the native
SkiaSharp/HarfBuzzSharp libraries into a single `PhotoSorter.App.exe`, which
extracts itself into a temp folder on first start – after extracting the
release zip, there is literally only that one `.exe` left.

**Why not for macOS/Linux as well:** With the `.app` bundle (item 27/28), macOS
already has a native, tested solution for "one thing to open"; Linux users who
extract a packaged `.zip` and run `chmod +x` are familiar with this way of
working. The user reported neither as a problem – a change there would only
have meant unnecessary risk on platforms that already work (see item 28 on the
skepticism towards `PublishSingleFile` with Avalonia/Skia).

**Leftover `.pdb` files:** `-p:DebugType=none` only suppresses the project's
own `PhotoSorter.App.pdb`; the two native
`libSkiaSharp.pdb`/`libHarfBuzzSharp.pdb` (together larger than the `.exe`
itself, approx. 100 MB) come as content items from the respective NuGet
packages and are therefore explicitly removed from the publish folder via
`rm`/`Remove-Item` before zipping – pure debug symbols, never needed at
runtime.

**Not verified on real Windows by me:** The build was produced successfully
locally (cross-published from a Mac) and the resulting folder was checked
(exactly one `.exe`), but for lack of a Windows machine in this environment it
was not actually started. `PublishSingleFile` +
`IncludeNativeLibrariesForSelfExtract` for self-contained Avalonia apps on
Windows is a documented pattern that is widespread in the Avalonia community,
but the first real practical test happens with the next `latest` build by the
user.

## 30. Toolbar layout: three-zone grid; target folder selection moved into the settings

At the user's request, the toolbar was rearranged: "Quelle" (Source) stays
left-aligned, "Anwenden" (Apply) is centered, and "Hilfe" (Help) and
"Einstellungen" (Settings) are grouped right-aligned (Settings at the far
right). The left/right target folder buttons have disappeared from the toolbar;
the selection now lives in the settings window as a separate tab "Zielordner"
(Target folders).

**Layout technique:** `ToolbarView.axaml` uses a `Grid` with
`ColumnDefinitions="*,Auto,*"` instead of a single `StackPanel`. The two outer
columns are equally wide star columns, so that the middle `Auto` column (Apply)
sits exactly in the middle of the entire toolbar width, regardless of how much
content is on the left or right - the standard trick for a three-zone toolbar
layout (left/center/right).

**New `TargetFoldersViewModel` (Core):** The complete left/right logic
(commands, display properties, "Ordner merken" persistence) was moved unchanged
out of `ToolbarViewModel` into its own, dialog-bound ViewModel class - the same
pattern as `HotkeyBindingViewModel` (item 24): freshly constructed by
`AvaloniaSettingsDialogService` every time the settings window is opened,
exposed as `SettingsViewModel.TargetFolders`. For this,
`AvaloniaSettingsDialogService` additionally gets
`IFolderPickerService`/`IProjectService` as constructor dependencies (both
already regularly registered, no change to the DI registration needed).

**What deliberately stayed in `ToolbarViewModel`:** The automatic restoration
of the remembered target folders at program start (`RestoreRememberedTargets`,
item 15/23) stays in `ToolbarViewModel`, although the associated selection UI
has moved away. Reason: `ToolbarViewModel` is guaranteed to be part of the
`MainWindowViewModel` graph constructed at startup, whereas
`TargetFoldersViewModel` (like `SettingsViewModel`) only comes into existence
when the user actually opens the settings window - but the restoration has to
happen regardless of whether that window is ever opened. The alternative
(introducing a separate startup hook or a `ProjectService` extension) would
have meant more code for the same effect.

## 31. Icon glyphs: font fallback chain instead of an icon library; reset zoom as a hotkey + status bar button

**Fixed missing toolbar icons:** `Avalonia.Fonts.Inter` (the app-wide default
font) contains no glyphs for pictogram symbols such as 📁/⚙/❓ - in Unicode,
these characters have "emoji presentation" by default and lie outside the glyph
coverage of a plain grotesque font like Inter, unlike e.g. the check mark ✔ (a
dingbat with default *text* presentation, which was therefore already visible
before). Instead of introducing an icon library or custom icon assets, a new
resource `FontFamily` (`PhotoSorterIconFontFamily` in `Colors.axaml`) gets a
fallback chain of the native color emoji fonts of all three target platforms
plus Inter as the last fallback:
`Segoe UI Emoji,Apple Color Emoji,Noto Color Emoji,Inter`. Avalonia resolves
per glyph which font in the list actually contains the respective character -
normal text still falls back to Inter, only the icon characters move to the
matching system emoji font. Applied to all toolbar buttons and the ⚠ warning
symbol for broken thumbnails (consistency/robustness, even though its
visibility had not been specifically reported).

**"Zoom zurücksetzen" (Reset zoom) (hotkey + button):** New
`HotkeyAction.ResetZoom` (default: Ctrl+0) and
`ImageViewerViewModel.ResetZoomCommand` - unlike the existing
`ToggleZoomModeCommand` (switches between fit and manual), this command always
ends up at "Bild einpassen" (Fit to window) via the already existing
`ResetZoomAndPan()` helper, regardless of the current mode. The associated
button sits in the status bar right next to the zoom percentage display.

**Command bridge instead of direct coupling:** `StatusBarViewModel` so far
deliberately had no dependency on `ImageViewerViewModel` (see
`MainWindowViewModel`'s class comment: "bridges state between siblings that
shouldn't reference each other directly", already solved this way for
`ZoomPercentage`). For the new button, the same pattern was extended to a
command: `StatusBarViewModel.ResetZoomCommand` is a simple settable property
(not a constructor parameter) that `MainWindowViewModel` sets once after
construction to `imageViewerViewModel.ResetZoomCommand` - no new coupling
between the sibling ViewModels, only an extension of the already established
bridging point.

## 32. macOS package (osx-arm64) was "damaged": the assembled `.app` bundle was not re-signed

**Symptom:** After extracting, macOS reported for `PhotoSorter.app` (osx-arm64)
that it "is damaged and can't be opened" - a hard error, not just the usual
Gatekeeper warning for unsigned apps.

**Cause, reproduced empirically (not just suspected):** `dotnet publish`
already signs the raw executable for arm64 ad hoc automatically (Apple requires
at least an ad hoc signature for Apple Silicon binaries, otherwise the process
does not start at all). However, `scripts/package.sh` then copies this already
signed file into a self-assembled `.app` bundle (`Contents/MacOS` +
`Contents/Resources` + `Info.plist`) - and the signature of the raw file does
not cover these newly added Info.plist/Resources. With
`spctl -a -vvv --type execute` (the actual Gatekeeper assessment command), this
could be reproduced exactly:
`"code has no resources but signature indicates they must be present"` - it is
precisely this seal inconsistency that macOS reports as "damaged" instead of
the normal "unidentified developer" warning once the quarantine flag is set
(simulated via `xattr -w com.apple.quarantine ...`, as a real browser/GitHub
download sets it).

**Fix:** `scripts/package.sh` now re-signs the fully assembled bundle as a
whole: `codesign --force --deep --sign - "$BUNDLE_DIR"` (ad hoc, `-sign -`
needs no Apple Developer certificate). After this step, the same `spctl` test
only showed the normal, expected `"rejected / source=no usable signature"` -
this is the regular "not notarized" message, which can be bypassed via
right-click → Open (already documented in README.md), no longer the hard
"damaged" error. Additionally verified: an attempt to start the quarantined,
re-signed app led to the normal `CoreServicesUIAgent` consent dialog ("from an
unidentified developer") instead of an immediate abort before process start.

The Windows and Linux packaging paths are not affected by this problem (no
`.app` bundle concept, no comparable code signing enforcement), so the change
was deliberately limited to the `osx-*` branch of `scripts/package.sh` - both
`make package`/`make package-all` and the `osx-x64`/`osx-arm64` matrix branch
of `.github/workflows/release.yml` call the same script and benefit
automatically, without the workflow file itself having to be changed.

## 33. No Apple notarization: the "Apple cannot check..." warning is deliberately accepted, not fixed

After item 32 (ad hoc signature fixes the hard "damaged" error), macOS packages
downloaded from GitHub still show the Gatekeeper message "Apple cannot check it
for malicious software" - the user explicitly confirmed that they would rather
have this documented than fixed by setting up real signing/notarization.

**Why this is not a bug that can be programmed away:** Every file downloaded
via a browser (or generally "from the internet") gets the
`com.apple.quarantine` flag set by macOS - locally built packages never have
it, and therefore run without complaint on the developer's machine (see the
user's observation that led to this investigation). An ad hoc signature
(`codesign -s -`, free of charge, item 32) does prevent the structural seal
defect, but it does not replace a real signature confirmed by Apple - that
would require a paid Apple Developer Program membership (99 USD/year), a
Developer ID certificate and a submission to Apple's notarization service.
Without that, **every** unsigned/non-notarized macOS app from the internet
shows this warning - not a PhotoSorter-specific problem, and it cannot be
avoided by packaging tricks alone.

**Decision:** Deliberately no notarization set up (it would require an Apple
Developer account including a certificate, which does not exist and cannot be
obtained by me). Instead documented in `README.md`: right-click → "Open", if
necessary additionally System Settings → Privacy & Security → "Open Anyway" for
newer macOS versions. Should this change (e.g. Netlogix sets up a developer
account), the necessary CI steps would be: store the certificate as a GitHub
secret, `codesign` with a real Developer ID instead of `-s -`, then add
`xcrun notarytool submit ... --wait` and `xcrun stapler staple` to the
`package` job for `osx-x64`/`osx-arm64`.

## 34. Four sorting directions (left/right/up/down) instead of two

At the user's request, PhotoSorter now supports four instead of two sorting
directions, each with its own configurable target folder. Right, up and down
are pure folder targets; only left may still alternatively be the trash
(unchanged from the specification).

**The order of the `SortAction` enum is a compatibility guarantee, not an
implementation detail:** `DecisionDto.Action` (in `.photosort` files)
serializes the enum value as an integer - no `JsonStringEnumConverter` is
configured. `Up`/`Down` were therefore deliberately appended at the end
(`Left=0, Right=1, Up=2, Down=3`), not inserted in between. A regression test
(`JsonProjectFileSerializerTests.LoadAsync_OldFileWithIntegerActionOne_StillResolvesToRight`)
loads a hand-written JSON file with `"Action": 1` and checks that it still
arrives as `SortAction.Right` - not just claimed, but proven. A real autosave
with 152 images, created before this change, was additionally loaded
successfully during the manual test run (organic evidence of backward
compatibility, in addition to the synthetic test).

**Generalization instead of quadruplication:**
`IProjectService.SetLeftTarget`/`SetRightTarget` were replaced by a single
`SetTarget(SortAction, TargetFolder)` (with `Project.GetTarget`/
`internal SetTarget` as switch-based helper methods behind it), instead of
writing four almost identical `SetXTarget` methods. For the same reason,
`IFileMoveService.ApplyAsync` changes from two positional `TargetFolder?`
parameters to an `IReadOnlyDictionary<SortAction, TargetFolder?>` - with four
(potentially more in the future) directions, the point had been reached where a
small lookup structure is more maintainable than a growing parameter list.

**Deliberately no more per-direction counters:** The user explicitly decided
against up/down counters in the status bar and confirmation dialog. This even
simplified `ApplySummary`/`ApplyConfirmationViewModel`: instead of
`LeftCount`/`RightCount`/`SkippedCount`, `SortedCount`/`SkippedCount` now
suffices (total number of all decisions, regardless of direction). The existing
`Project.LeftCount`/`RightCount` in the status bar remained unchanged (not part
of the request, still only relevant for these two directions).

**Vertical swipe animation without rotation:** `ImageViewerViewModel` gets a
new `SwipeOffsetY` property; `AnimateAndRecordAsync` selects an (x, y) sign
pair via a switch over all four `SortAction` values. The existing slight
rotation (`SwipeRotationAngle`) stays coupled exclusively to the horizontal
axis (0 for up/down) - a purely vertical glide without sideways tilt reads more
coherently for an up/down movement than a forced rotation that was designed for
left/right.

**Hotkey reassignment:** All four arrow keys are now reserved exclusively for
sorting (`SortLeft`/`SortRight`/`SortUp`/`SortDown`); image navigation
(`PreviousImage`/`NextImage`, which also affects the highlighting in the
thumbnail bar) is now on **A**/**D**. Users with bindings they have already
customized are not affected - `HotkeyService` only overlays the default values
with persisted deviations anyway.

## 35. Zoom centering fix: fit-scale hint instead of a size jump on the first mouse wheel zoom

**Cause, reproduced empirically:** When transitioning from "Bild einpassen"
(Fit to window) (`Stretch="Uniform"`, usually considerably smaller than 100 %)
into manual zoom (`Stretch="None"`, native pixel size), `ApplyZoomDelta` always
started from `baseline = 1.0` - an abrupt jump from the previously visible,
fitted size to ~110 % of the real pixel size in a single frame. This looked
like the image section being shifted, although
`RenderTransformOrigin="0.5,0.5"` has always performed the actual scaling
centered - the bug was the size jump, not the centering itself.

**Fix without changing the meaning of "100 %":** `ApplyZoomDelta` gets a new
optional parameter `currentDisplayScale`. As long as the zoom mode is still
"fit", `ImageViewerView.axaml.cs` computes the actually visible scale before
the actual zoom step
(`Math.Min(Bounds.Width/PixelWidth, Bounds.Height/PixelHeight)` - deliberately
the same min principle as `Stretch.Uniform` itself) and passes it as the base
value for the transition. Without a caller supplying the hint (every existing
test, `ToggleZoomMode`, further zoom steps in manual mode), the behavior stays
exactly as before - in particular, "100 %" (double-click toggle) is still the
real native pixel size (architecture decision #13 unchanged). The pure view
layer computation (step 2) could not be tested automatically for lack of
Avalonia layout in the unit test; the ViewModel logic itself (step 1) is fully
tested (`ImageViewerZoomTests`).

## 36. RAW performance: no PNG detour, bitmap decoding in the background at screen size

**Problem:** With RAW files, the app hung for several seconds when sorting in
quick succession. Every image was fully decoded and re-encoded as PNG
(benchmark: ~6 s for 6000×4000), and the PNG was then decoded again
synchronously on the UI thread (`PngBytesToBitmapConverter`). In addition, the
cache decoded the current image twice (preload and `GetAsync` knew nothing of
each other), preloads could not be canceled, and old bitmaps (~96 MB native)
were never released.

**Decision:**
- `IImageDecoder.LoadDisplayBytesAsync` returns bytes that Avalonia decodes
  natively: JPEG/PNG/WebP/BMP/GIF unchanged (header check only via
  `Image.Identify`, so that errors are still reported in Core), for RAW the
  embedded preview JPEG unchanged, only TIFF is re-encoded once as JPEG (Q95).
- `ImageCache` stores the decoding *tasks*: work in progress is shared,
  canceled when leaving the window, at most two decodes in parallel, current
  image first.
- `ImageViewerView` decodes the bitmap on the thread pool with
  `Bitmap.DecodeToWidth` to screen width and releases the previous one. In
  manual zoom, the image is fixed to its native pixel size (`Width`/`Height`
  instead of `Stretch="None"`) and replaced by a full decode - "100 %" remains
  the real native pixel size (#13, #35 unchanged).
- A sort key press while the swipe animation is running is ignored instead of
  sorting unseen images.
- Thumbnails decode with `DecoderOptions.TargetSize`; the bar uses
  `VirtualizingStackPanel`.

## 37. Atomic autosave, Apply no longer aborts halfway through

- **Autosave:** Project and settings files are written via `AtomicJsonFile`:
  first to `<file>.tmp`, then replaced via `File.Move(..., overwrite:
  true)`, and only one write at a time. Previously, `File.Create` wrote
  directly to the target file, and the un-awaited autosaves on every decision
  could overlap - a crash while writing left truncated JSON behind, and the
  session was gone on the next start.
- **Apply:** `FileMoveService` catches every error per file (including the
  `OperationCanceledException` that the Windows Recycle Bin dialog throws on
  "Cancel") and reports it as an individual error. Real cancellations via the
  `CancellationToken` end the loop but still return the files moved so far.
  Otherwise files already moved would remain in the project, and project and
  disk would diverge.

## 38. ImageSharp replaced by SkiaSharp + LibTiff.NET

**Problem:** The security vulnerabilities in ImageSharp 3.1.12 (including heap
out-of-bounds during TIFF decoding) are only fixed from 3.2.0 or 4.1.x on - and
from 3.2 on, every release build fails without a Six Labors license key.

**Decision:** ImageSharp is thrown out. After #36, Core only needs image
processing for format detection/header checks, thumbnails and TIFF:
- **SkiaSharp** (the same version that Avalonia ships with) for detection,
  decoding (JPEG with DCT scaling for thumbnails), scaling and encoding
  (`ImageCodec`).
- **BitMiracle.LibTiff.NET** (BSD license) only for TIFF, which Skia does not
  read.
- Unreadable images throw `InvalidDataException` (added to
  `RecoverableImageErrors` - despite its namespace, it does *not* inherit from
  `IOException`).
- Decoders/generators are now called `StandardImageDecoder` /
  `StandardThumbnailGenerator`. The test project includes
  `SkiaSharp.NativeAssets.Linux.NoDependencies` for the Linux CI.

## 39. Zoom via render transform, zoom towards the mouse pointer, bounded panning

**Problem:** In manual zoom, the `Image` got its native size through layout.
However, during arrange, Avalonia limits a centered element to the available
space - so only a central viewport-sized section was drawn, which was then
scaled: the image seemingly ended up outside the visible area. Panning was only
possible with the middle mouse button.

**Decision:**
- In the layout, the image always stays fitted (`Stretch="Uniform"`); manual
  zoom is now only the `ScaleTransform` with `ZoomFactor / fit scale`. Skia
  draws from the full-resolution bitmap in doing so - it stays sharp.
- Mouse wheel zoom keeps the image content under the mouse pointer in place.
- Panning is bounded so that the image always fills the viewport (or stays
  centered as long as it is smaller).
- The math lives in `ZoomGeometry` (Core), where it is testable.

**Addendum (cause found via a headless render test):** Avalonia 12 reads
`RenderTransformOrigin="0.5,0.5"` as an *absolute* point (0.5 px from the top
left corner), not as the center. Zoom and swipe rotation therefore rotated and
scaled around the corner, and the pan limit, designed for scaling around the
center, left the right/lower half of the image unreachable. Fix:
`RenderTransformOrigin="50%,50%"`.

**Zoom display:** The status bar shows `ImageViewerViewModel.DisplayedZoom` -
in fit mode the actual fit scale (`FitScale`, reported by the view) instead of
a flat 100 %. On Retina displays, "100 %" now means real 1:1 screen pixels
(native size in DIPs = pixels / `RenderScaling`), as originally intended in
#13.

## 40. RAW in full quality via Magick.NET, sharp version is preloaded

**Problem:** RAW images were pixelated. `RawPreviewReader` read the EXIF
thumbnail (typically 160×120) instead of the large embedded preview. The
synthetic tests did not notice this because they only contained one preview.
The large preview is not always sufficient either: Sony A7 III and A6400 only
embed 1616×1080, only newer models (e.g. A7 IV) full resolution.

**Decision:**
- **Magick.NET-Q8** (Apache 2.0, contains LibRaw) replaces `MetadataExtractor`.
  `Ping` returns the largest preview in milliseconds, `Read` develops the
  sensor data (approx. 1 s). This also makes CR3 and RW2 work (item 22). The
  same library reads HEIC, AVIF, JPEG XL and JPEG 2000; other Magick formats
  (SVG, scripts, ...) are blocked by an allowlist. The packages get larger.
- **Two stages:** `LoadDisplayBytesAsync` returns the preview,
  `LoadFullQualityBytesAsync` the developed image - or null if the preview
  already has (nearly) full resolution. When swapping, the on-screen size stays
  the same even in manual zoom.
- **Tonal values:** LibRaw does not know the camera's processing, and on the
  A7 III the result was much darker than the preview. The histograms are
  therefore matched to the preview per channel.
- **Preloading:** ±5 images including the sharp version. Up to three workers
  (depending on CPU cores) pick the most important pending image anew each
  time, the current one first. Measured (24 MP, M-series Mac): preview after
  approx. 20 ms, sharp after 140-190 ms; without preloading approx. 1.9 s.
  Cost: roughly 100-200 MB of cache.
- `BitmapInterpolationMode="HighQuality"` for the displayed image, so that
  downscaled images (all formats) show no jagged edges.
- The tests generate a real small DNG (`MinimalRawBuilder`); it was
  additionally verified with original files from the A7 III, A7 IV, A6400, GH5
  (RW2) and EOS R6 (CR3).

## 41. Orientation (EXIF Orientation) is applied during decoding

Avalonia ignores the orientation recorded in the file, so portrait photos lay
on their side. `ImageCodec.Decode` rotates the decoded bitmap; view and
thumbnails both use this path. The bytes in the cache remain unchanged - this
avoids another JPEG compression. Only fully developed RAW images are rotated
before the encoding that is necessary anyway.

## 42. UI language: typed texts in Core, live switching, one app for all languages

- **One app instead of one package per language:** separate builds would double
  the packages and still share settings and session.
- **`UiTexts` instead of `.resx`:** each language is one instance of a class
  whose properties are all `required`, so the compiler rejects a language that
  lacks a text. Adding a language means adding an instance and listing it in
  `Localizer.Languages`.
- **`Localizer.Instance` is static, not a DI service:** XAML binds to it
  directly (`{Binding Texts.X, Source={x:Static loc:Localizer.Instance}}`), and
  its `PropertyChanged` updates all open windows without a restart. Tests that
  switch the language run in a non-parallel xUnit collection.
- **Default:** `AppSettings.Language` is null until the user picks a language;
  until then German systems get German and all others English.
- **No flags in the selection:** Windows does not render flag emojis, and a flag
  stands for a country, not a language.
- Log messages stay English; error texts from the operating system or .NET are
  shown as they are.
