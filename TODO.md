# PhotoSorter – Development phases

Source: `PhotoSorter Entwicklungsplan.pdf`. A phase only counts as complete once
it compiles, produces no compiler warnings, is tested and documented, does not
impair existing features and is cleanly integrated into MVVM (Definition of
Done).

- ✅ Phase 1 — Project setup (Avalonia, MVVM, DI, logging, configuration) → empty window
- ✅ Phase 2 — Basic layout (toolbar, thumbnail bar, image area, status bar), no features yet
- ✅ Phase 3 — Load folders (select folder, find images recursively, build image list)
- ✅ Phase 4 — Image display (first/next/previous image, no animations)
- ✅ Phase 5 — Thumbnail system (preview images, thumbnail bar, mark current selection)
- ✅ Phase 6 — Zoom (mouse wheel, pan, fit image, 100 %)
- ✅ Phase 7 — Hotkeys (left, right, undo, fullscreen, configurable)
- ✅ Phase 8 — Sorting system (store decisions, images disappear from list, update counters, no file operations yet)
- ✅ Phase 9 — Undo (any number of steps back)
- ✅ Phase 10 — Project file (save, load, automatic restore)
- ✅ Phase 11 — File operations (move after confirmation, trash, error handling)
- ✅ Phase 12 — Animations (swipe, thumbnail animation, smooth transitions)
- ✅ Phase 13 — Performance (asynchronous loading, thumbnail cache, image cache, memory optimization)
- ✅ Phase 14 — RAW support (load preview, test large RAW files)
- ✅ Phase 15 — Settings (hotkeys, dark mode, animations, remember folders)
- ✅ Phase 16 — Error handling (damaged images, missing files, access errors, project recovery)
- ✅ Phase 17 — Polish (icons, tooltips, keyboard shortcuts, window sizes, optimize animations)
- ✅ Phase 18 — Version 1.0 (clean up code, comments, documentation, tests, release)

## Phase 1 — Details

- Solution with three projects: `PhotoSorter.Core` (Models/Services/ViewModels),
  `PhotoSorter.App` (Avalonia Views + Composition Root), `PhotoSorter.Tests`
  (xUnit).
- Dependency Injection via `Microsoft.Extensions.DependencyInjection`,
  registration centralized in
  `PhotoSorter.Core.DependencyInjection.ServiceCollectionExtensions`.
- Logging via `Microsoft.Extensions.Logging` + Serilog (console + rolling file
  under `%AppData%/PhotoSorter/logs`).
- Configuration/settings: `ISettingsService` + `JsonSettingsService`, JSON file
  under `%AppData%/PhotoSorter/settings.json`; currently only window size, will
  be extended in later phases.
- Dark theme hard-coded (see `docs/architecture-decisions.md`, item 5).
- Result manually verified: `dotnet build` (0 errors, 0 warnings), `dotnet run`
  starts without an exception, settings file and logs are created correctly
  under `%AppData%/PhotoSorter`.
- Tests: `JsonSettingsServiceTests` (defaults, round trip, corrupt file) —
  3/3 green.

## Phase 2 — Details

- Four new Views + ViewModels according to the SDD architecture chapter:
  `ToolbarView`, `ThumbnailBarView`, `ImageViewerView`, `StatusBarView`, each
  with its corresponding ViewModel in `PhotoSorter.Core.ViewModels`.
  `MainWindowViewModel` composes all four; `MainWindow.axaml` arranges them in a
  Grid (toolbar/thumbnail bar/image area/status bar).
- Color palette according to UI-Design.md ("Dark Mode") as app resources in
  `Styles/Colors.axaml` (background, toolbar, accent, highlight, text).
- No features yet: toolbar buttons without `Command` binding, thumbnail and
  image areas are empty containers, status bar shows the "nothing loaded" state
  (0/0/0, "Kein Bild geladen" (No image loaded)).
- **Bug fix found during verification:** sync-over-async deadlock in
  `JsonSettingsService`, triggered by `.GetAwaiter().GetResult()` in
  `App.axaml.cs` on startup/shutdown. Fixed with `ConfigureAwait(false)`
  throughout the Core services (see `docs/architecture-decisions.md`, item 8).
  Covered by two regression tests.
- Result manually verified: `dotnet build` (0 errors, 0 warnings), app starts
  without errors both with and without an existing `settings.json` (exactly the
  scenario that had triggered the deadlock).
- Tests: 8/8 green (3 from Phase 1 + 3 new StatusBarViewModel tests + 2 deadlock
  regression tests).

## Phase 3 — Details

- New models: `ImageFile` (file name/path/size), `Project` (source folder +
  image list; grows in Phase 8/10 by decisions/persistence).
- New Core services: `IFolderScannerService`/`FolderScannerService` (recursive,
  asynchronous folder search using `SupportedImageFormats`,
  `IgnoreInaccessible` against access errors in subfolders),
  `IProjectService`/`ProjectService` (holds the current `Project`, fires
  `ProjectChanged`).
- Two new abstractions for clean MVVM: `IFolderPickerService` (native folder
  dialog, implementation in `PhotoSorter.App`) and `IUiDispatcher` (UI thread
  marshaling for ViewModels reacting to Core events that can be raised from a
  background thread) — see `docs/architecture-decisions.md`, item 9.
- `ToolbarViewModel.SelectSourceFolderCommand` opens the folder dialog
  (multiple selection possible, see SDD/UI design) and loads a new project from
  it; `StatusBarViewModel` reacts to `ProjectChanged` and shows the image
  position and the "Offen" (Open) counter.
- `SupportedImageFormats`: central list of all recognized file extensions
  (mandatory formats + optional GIF), basis for a later RAW/HEIC extension
  (Phase 14) without changes to the scan logic.
- Result manually verified: `dotnet build` (0 errors, 0 warnings), app starts
  without errors (complete DI resolution including new services successful).
- Tests: 31/31 green (`SupportedImageFormatsTests`, `FolderScannerServiceTests`,
  `ProjectServiceTests`, `ToolbarViewModelTests`, extended
  `StatusBarViewModelTests`).

## Phase 4 — Details

- `IImageDecoder`/`ImageSharpImageDecoder` (Core): decodes every mandatory
  format (including TIFF) uniformly to PNG bytes via `SixLabors.ImageSharp`
  **3.1.x** (not 4.x — license change, see `docs/architecture-decisions.md`,
  item 10).
- Avalonia's `Bitmap` demonstrably cannot be constructed without a running
  Avalonia app (spike test). Therefore Core only delivers bytes;
  `PngBytesToBitmapConverter` (App) turns them into a `Bitmap` during binding.
- `IProjectService` extended with `CurrentIndex`, `MoveNext()`, `MovePrevious()`
  and `CurrentIndexChanged` — central, shared position management instead of
  duplication in individual ViewModels (item 11).
- `ImageViewerViewModel` automatically loads the first image after
  `ProjectChanged` and offers `NextImageCommand`/`PreviousImageCommand` with
  correct `CanExecute` at the image boundaries.
- Interim arrow key navigation (up/down only) directly in
  `MainWindow.axaml.cs`, clearly marked as a temporary solution before Phase 7
  (item 12) — left/right remain untouched for the sorting actions (Phase 8).
- Manually verified: `dotnet build` (0/0), app starts without errors. The visual
  end-to-end check (click "Quelle" (Source) → image appears) could not be
  performed in this environment for lack of GUI interaction and should be done
  manually later.
- Tests: 45/45 green, new among them: `ImageViewerViewModelTests`,
  `ImageSharpImageDecoderTests` (real decode round trip for PNG/JPEG/BMP/TIFF,
  no fakes), extended `ProjectServiceTests` (navigation).

## Phase 5 — Details

- `IThumbnailGenerator`/`ImageSharpThumbnailGenerator`: resize to max. 100×100
  (UI-Design.md), PNG output like `IImageDecoder`.
- `ThumbnailItemViewModel` per image (thumbnail bytes, `IsCurrent`,
  `SelectCommand` to jump to the respective position); the index is resolved
  dynamically on click via `IProjectService.Current.Images` instead of being
  cached, so that later removals from the list (Phase 8) cannot produce stale
  indices.
- `ThumbnailBarViewModel` generates thumbnails in parallel with limited
  concurrency (`Parallel.ForEachAsync`, `ProcessorCount / 2`) in the background,
  so that thousands of images do not block the UI; every UI update goes through
  `IUiDispatcher`.
- `IProjectService` extended with `MoveTo(int)` (basis for `MoveNext`/
  `MovePrevious`, now also for click navigation).
- View: `ItemsControl` with a horizontal `StackPanel`, orange highlight
  (`CurrentThumbnailBorderBrushConverter`, see UI-Design.md "Markierung: Orange"
  (Highlight: orange)) around the current thumbnail, automatic scrolling to the
  selection via `ContainerFromItem(...).BringIntoView()` in the code-behind
  (view behavior, no business logic).
- Manually verified: `dotnet build` (0/0), app starts without errors.
- Tests: 50/50 green, new among them: `ThumbnailBarViewModelTests` (population,
  highlight, parallel generation, click navigation, index sync on
  `CurrentIndexChanged`).

## Phase 6 — Details

- `ImageViewerViewModel` extended with `ZoomMode` (Fit/Manual), `ZoomFactor`,
  `PanOffsetX/Y`; every new image resets zoom/pan (default: fully visible,
  UI-Design.md).
- Mouse wheel → `ApplyZoomDelta` (zoom step 1.1, limits 10 %–800 %); drag with
  middle mouse button → `SetPan`; double click → `ToggleZoomModeCommand`
  (fit ↔ 100 %) — mouse controls exactly according to architecture decision 1.
- `ZoomModeToStretchConverter` switches between `Stretch.Uniform` (fit) and
  `Stretch.None` (100 % basis for further zoom), see
  `docs/architecture-decisions.md`, item 13.
- `MainWindowViewModel` mirrors `ImageViewerViewModel.ZoomFactor` into
  `StatusBarViewModel.ZoomPercentage` — deliberately via the shared coordinator
  instead of direct ViewModel-to-ViewModel coupling. The status bar now also
  shows zoom percentage and file name (UI-Design.md example).
- Manually verified: `dotnet build` (0/0), app starts without errors.
- Tests: 61/61 green, new among them: `ImageViewerZoomTests` (zoom limits, pan
  guard, toggle behavior), `MainWindowViewModelTests` (zoom percentage
  synchronization).

## Phase 7 — Details

- `HotkeyAction` (enum), `HotkeyChord` (record, key as string instead of
  `Avalonia.Input.Key` — see `docs/architecture-decisions.md`, item 14),
  `IHotkeyService`/`HotkeyService` with default bindings exactly according to
  SoftwareDesign.md/UI-Design.md.
- `MainWindow.axaml.cs` resolves every key press via `IHotkeyService.Resolve`
  and dispatches to the matching ViewModel commands; completely replaces the
  Phase 4 interim solution. Fullscreen toggle (F) newly implemented.
- `SortLeft`/`SortRight`/`Skip`/`Undo` already resolve correctly, but have no
  effect yet (Phase 8/9 provide the commands behind them).
- Manually verified: `dotnet build` (0/0), app starts without errors (including
  `IHotkeyService` resolution in `MainWindow`).
- Tests: 73/73 green, new among them: `HotkeyServiceTests` (default bindings,
  modifier keys, rebinding, reset, record formatting).

## Phase 8 — Details

- `SortAction` (enum), `SortDecision` (record). `Project` manages decisions
  internally (`AddDecision`/`RemoveLastDecision`/`IsDecided`), but remains
  immutable in `Images`/`SourceFolders` — see `docs/architecture-decisions.md`,
  item 15.
- `IProjectService.RecordDecision(SortAction)`: stores the decision for the
  current image and automatically jumps to the next open image;
  `MoveNext`/`MovePrevious` skip already decided images;
  `HasNextImage`/`HasPreviousImage` for correct `CanExecute` states. New event
  `DecisionsChanged` (separate from `CurrentIndexChanged`, so that the thumbnail
  bar only re-filters on actual decisions, not on every plain navigation).
- `ImageViewerViewModel`: `SortLeftCommand`/`SortRightCommand`/`SkipCommand`,
  now fully reachable via hotkeys (left/right/space bar).
- `ThumbnailBarViewModel`: removes sorted images from the display
  (`RemoveDecidedThumbnails`); highlight logic switched to image reference
  instead of list position (bug fix: after removal, `Thumbnails[i]` no longer
  corresponded to `Project.Images[i]`).
- `StatusBarViewModel` now shows real left/right/open counters instead of
  placeholder values.
- Manually verified: `dotnet build` (0/0), app starts without errors.
- Tests: 89/89 green, new among them: `ProjectTests`, extended
  `ProjectServiceTests` (decisions, navigation skips decided images),
  `ImageViewerSortingTests`, extended `ThumbnailBarViewModelTests` and
  `StatusBarViewModelTests`.

## Phase 9 — Details

- `IProjectService.Undo()` uses `Project.RemoveLastDecision()` prepared in
  Phase 8; "any number of steps back" follows automatically from the Decisions
  list (see `docs/architecture-decisions.md`, item 16).
- `ImageViewerViewModel.UndoCommand` (`CanUndo` = at least one decision exists),
  reachable via Backspace (configurable) and additionally hard-wired via Ctrl+Z
  (the SDD requires both).
- Undo automatically jumps back to the restored image, even if all images had
  already been sorted (`CurrentIndex` was -1).
- Manually verified: `dotnet build` (0/0), app starts without errors.
- Tests: 96/96 green, new among them: undo tests in `ProjectServiceTests`
  (single step, multiple in reverse order, after complete sorting, no-op without
  decisions) and `ImageViewerSortingTests`.

## Phase 10 — Details

- Toolbar "Links" (Left)/"Rechts" (Right) now functional: `TargetFolder` model
  (trash or real path), `IProjectService.SetLeftTarget`/`SetRightTarget`, flyout
  menu on the "Links" button (choose trash/folder), display of the chosen target
  as a tooltip.
- `ProjectFileDto`/`TargetFolderDto`/`DecisionDto` (Core/Models/Persistence) as
  a file format decoupled from the domain model;
  `IProjectFileSerializer`/`JsonProjectFileSerializer` for the actual JSON
  (de)serialization.
- `IProjectService.SaveAsync`/`OpenAsync`: persists/loads source folders, order
  (image paths), target folders, decisions, current position. Missing image
  files are skipped on load (with a log warning instead of a crash).
- Automatic saving after every decision/every load
  (`ProjectChanged`/`DecisionsChanged`) into a fixed autosave file; automatic
  loading on startup, if present — deliberately without distinguishing between
  crash and normal exit (see `docs/architecture-decisions.md`, item 17).
- Bug fix during implementation: `ImageViewerViewModel`/`ThumbnailBarViewModel`
  did not proactively initialize themselves from already existing project state;
  fixed, so that restoring works correctly regardless of the ViewModel
  construction order.
- Manually verified: `dotnet build` (0/0), app starts without errors both
  without an autosave file and with a deliberately damaged autosave file (clean
  fallback to an empty state instead of a crash).
- Tests: 109/109 green, new among them: `JsonProjectFileSerializerTests`, target
  folder and save/open tests in `ProjectServiceTests` (including a real file
  round trip and a missing image file), extended `ToolbarViewModelTests`.

## Phase 11 — Details

- `IFileMoveService`/`FileMoveService`: executes all move operations in one
  batch, on errors skips only the affected file ("Restliche Dateien weiter
  bearbeiten" (Continue processing the remaining files)), prevents overwriting
  through automatic renaming (`name (1).ext`) on a name collision at the target.
- `ITrashService`/`PlatformTrashService`: real trash on Windows, Finder
  `osascript` trick on macOS, permanent deletion as fallback otherwise — all in
  one class, see `docs/architecture-decisions.md`, item 18.
- New toolbar button "Anwenden" (Apply) opens the final dialog
  (`IApplyConfirmationDialogService`, shows left/right/skipped counters) and,
  after confirmation, runs `IFileMoveService.ApplyAsync`;
  `IProjectService.RemoveAppliedImages` permanently removes successfully moved
  images from the project (see item 19), failed ones are kept as open decisions.
- Result/error display via a simple `IMessageDialogService` — deliberately
  minimal, more detailed error handling follows in Phase 16.
- "Projekt speichern" (Save project) as a third button in the final dialog
  deliberately omitted (automatic saving already covers this, see item 19).
- Manually verified: `dotnet build` (0/0), app starts without errors.
- Tests: 124/124 green, new among them: `FileMoveServiceTests` (real files in
  temp directories: move, trash call, missing target folder, missing source
  file, name collision), `Project.RemoveImages` tests,
  `ProjectService.RemoveAppliedImages` tests, extended `ToolbarViewModelTests`
  (Apply flow including cancel/error case).

## Phase 12 — Details

- `ImageViewerViewModel`: `SwipeOffsetX`/`SwipeRotationAngle`/`SwipeOpacity` +
  `AnimationsEnabled` (from `AppSettings`, on by default). `SortLeft`/
  `SortRight` are now asynchronous: set transform to end state → wait ~150 ms →
  store decision → reset transform.
- `ImageViewerView.axaml`: outer swipe container with `Transitions` on
  `TranslateTransform.X`, `RotateTransform.Angle`, `Opacity` — Avalonia handles
  the actual interpolation declaratively (see `docs/architecture-decisions.md`,
  item 20).
- Thumbnail fade-in on first appearance (`NullToOpacityConverter` + `Opacity`
  transition); removal of sorted thumbnails deliberately remains instant
  (simplification, see item 20).
- Important bug fix during implementation: existing tests that called
  `SortLeftCommand.Execute(null)` synchronously had to be changed to
  `await ...ExecuteAsync(null)`, because the decision is now only stored after
  the animation.
- Manually verified: `dotnet build` (0/0), app starts without errors.
- Tests: 129/129 green, new among them: mid-flight and end state tests for the
  swipe animation, settings initialization test for `AnimationsEnabled`.

## Phase 13 — Details

- `IImageCache`/`ImageCache` (Core): keeps decoded PNG bytes for a window
  `current index ± 2` in memory, evicts everything outside it on every position
  change, preloads missing window images in the background — see
  `docs/architecture-decisions.md`, item 21.
- `ImageViewerViewModel` uses `IImageCache` instead of `IImageDecoder` directly;
  `UpdateCacheWindow()` is called on every position change.
- Thumbnail generation (Phase 5) and folder scan (Phase 3) were already fully
  asynchronous with limited parallelism — no change needed here, only the image
  cache was the missing building block.
- Not empirically measured with thousands of real images (see item 21) — the
  architecture is designed for it, a practical test with a large photo
  collection is recommended.
- Manually verified: `dotnet build` (0/0), app starts without errors.
- Tests: 135/135 green, new among them: `ImageCacheTests` (cache hit, window
  eviction, background preloading, no re-decoding of already cached images),
  extended `ImageViewerViewModelTests` (window shift on navigation).

## Phase 14 — Details

- `SupportedImageFormats.Raw`/`IsRaw`: CR2, CR3, NEF, ARW, RAF, DNG, ORF, RW2.
- `RawPreviewReader` (internal, shared) extracts the embedded preview JPEG via
  `MetadataExtractor`; `RawPreviewImageDecoder` and `RawThumbnailGenerator`
  re-encode it to PNG and thumbnail PNG respectively.
- `CompositeImageDecoder`/`CompositeThumbnailGenerator` choose between the RAW
  and the standard path based on the file extension — as the only newly
  registered `IImageDecoder`/`IThumbnailGenerator` implementation, without
  touching `ImageViewerViewModel`/`ThumbnailBarViewModel`/`ImageCache` (exactly
  the extensibility targeted in Phase 1).
- Before implementation, empirically verified with a synthetic test TIFF that
  the offset interpretation for TIFF-based RAW formats is correct (see
  `docs/architecture-decisions.md`, item 22) — no blind assumption.
- Known, documented gap: CR3 and RW2 are recognized/listed, but preview
  extraction fails for them structurally with the library used (caught in a
  controlled way, no crashes).
- Manually verified: `dotnet build` (0/0), app starts without errors.
- Tests: 150/150 green, new among them: `RawPreviewTests` (real extraction
  round trip against a synthetic TIFF, error case),
  `CompositeImageDecoderTests`, extended `SupportedImageFormatsTests`.

## Phase 15 — Details

- `AppSettings` extended with `HotkeyBindings`, `LastSourceFolders`,
  `LastLeftTargetIsTrash`, `LastLeftTargetPath`, `LastRightTargetPath`.
- `ISettingsService.SettingsChanged` event (new): allows already constructed
  singletons (e.g. `ImageViewerViewModel.AnimationsEnabled`) to react to
  settings changes live, without a restart.
- `HotkeyService` now loads/saves bindings via `ISettingsService` (default
  values remain the fallback for everything that has not been overridden)
  instead of living only in memory.
- `HotkeyBindingViewModel` (new, Core): one row in the hotkey editor —
  start/cancel recording, conflict check against `IHotkeyService.Resolve`,
  applying the new assignment. See `docs/architecture-decisions.md`, item 24,
  for the conflict detection and the recording mechanics.
- `SettingsViewModel` (new, Core): animations toggle (persists immediately via
  `ISettingsService.SaveAsync`), fixed dark mode note, list of all
  `HotkeyBindingViewModel`, reset-to-default command.
- `ISettingsDialogService`/`AvaloniaSettingsDialogService` (new): opens
  `SettingsWindow` modally over the main window, creates a fresh
  `SettingsViewModel` per call (see item 24) — analogous to the existing
  `IApplyConfirmationDialogService` pattern.
- `SettingsWindow.axaml`/`.axaml.cs` (new, App): sections "Darstellung"
  (Appearance) (dark mode fixed, animations switch), "Ordner merken" (Remember
  folders) (info text) and "Hotkeys" (list with an "Ändern" (Change) button per
  action, keyboard recording in the code-behind, conflict message inline,
  "Standardwerte" (Defaults) button). The "Einstellungen" (Settings) button in
  the toolbar is now wired up (`ToolbarViewModel.OpenSettingsCommand`).
- "Ordner merken": `IFolderPickerService.PickFoldersAsync`/`PickFolderAsync`
  have a new optional `suggestedStartLocation` parameter;
  `AvaloniaFolderPickerService` resolves it via
  `IStorageProvider.TryGetFolderFromPathAsync`. Source folders are only
  suggested as the dialog start location, whereas left/right target folders are
  automatically restored as active `Project` targets on startup (provided the
  folder still exists) — rationale in `docs/architecture-decisions.md`, item 23.
- Manually verified: `dotnet build` (0/0), app starts without errors (started in
  the background, log checked, exited cleanly).
- Tests: 173/173 green, new among them: `HotkeyBindingViewModelTests`,
  `SettingsViewModelTests`, extended `HotkeyServiceTests` (persistence, loading
  from settings) and extended `ToolbarViewModelTests` ("Ordner merken"
  persistence and restore, settings dialog call).

## Phase 16 — Details

- **Systematic gap found and closed:** `UnauthorizedAccessException` does not
  inherit from `IOException` and was therefore overlooked in almost every
  existing error handling spot in the project (`JsonSettingsService`,
  `JsonProjectFileSerializer`, `ProjectService.AutoSaveAsync`,
  `ToolbarViewModel.SelectSourceFolderAsync`, image decoding). Added everywhere.
  Details and rationale in `docs/architecture-decisions.md`, item 25.
- **Critical bug fix:** `JsonSettingsService.LoadAsync` and
  `JsonProjectFileSerializer.LoadAsync` opened the file BEFORE the protecting
  `try` block - an unreadable `settings.json` would have crashed the whole app
  right at startup (App.axaml.cs calls `LoadAsync` synchronously before a window
  exists). Fixed; with regression tests reproducing it using
  `File.SetUnixFileMode(..., UnixFileMode.None)`.
- `RecoverableImageErrors` (new, Core, `internal`): central classification "is
  this error a reason to skip this one image instead of crashing"
  (`IOException`, `UnauthorizedAccessException`, `NotSupportedException`,
  `SixLabors.ImageSharp.ImageFormatException`), now shared by `ImageCache`,
  `ImageViewerViewModel` and `ThumbnailBarViewModel` instead of being maintained
  independently three times. In particular closes the gap that
  `InvalidImageContentException` (actual image corruption) was not caught so
  far, only `UnknownImageFormatException` (unknown format).
- `ImageViewerViewModel.ImageLoadErrorMessage`/`HasImageLoadError` (new):
  visible, German-language error message ("Datei nicht gefunden" (File not
  found) / "Kein Zugriff auf die Datei" (No access to the file) / "beschädigt
  oder nicht unterstütztes Format" (damaged or unsupported format)) centered
  over the image area in `ImageViewerView.axaml`, instead of a silent blank
  area.
- `ThumbnailItemViewModel.HasError`/`ToolTipText` (new): broken thumbnails show
  a ⚠ overlay and an adapted tooltip in the thumbnail bar.
- `FolderScannerService`: the scan per source folder is now individually guarded
  with `try`/`catch`, so that a folder that has become inaccessible in the
  meantime does not discard the images found in other, already successfully
  scanned folders.
- Manually verified: `dotnet build` (0/0), app starts without errors (started in
  the background, log checked, exited cleanly).
- Tests: 190/190 green, new among them: `RecoverableImageErrorsTests`, extended
  `ImageViewerViewModelTests`/`ThumbnailBarViewModelTests` (load errors, access
  errors, error reset on successful subsequent navigation), as well as real file
  system based regression tests with `UnixFileMode.None` in
  `JsonSettingsServiceTests`, `JsonProjectFileSerializerTests` and
  `FolderScannerServiceTests` (automatically skipped on Windows).

## Phase 17 — Details

- **Icons:** Unicode glyphs as button prefixes in `ToolbarView.axaml`
  (📁 Quelle (Source), ⬅ Links (Left), ➡ Rechts (Right), ✔ Anwenden (Apply),
  ⚙ Einstellungen (Settings), ❓ Hilfe (Help)) instead of a new icon asset
  pipeline. Rationale in `docs/architecture-decisions.md`, item 26.
- **Tooltips:** all toolbar buttons now have an explanatory `ToolTip.Tip`;
  Links/Rechts additionally show the currently selected target.
- **Keyboard shortcuts ("Hilfe"):** the previously unwired "Hilfe" button now
  opens an overview of all current keyboard shortcuts
  (`ToolbarViewModel.ShowHelpCommand`, via the existing
  `IMessageDialogService`). Since hotkeys can be rebound since Phase 15, the
  overview reads live from `IHotkeyService.Bindings` instead of showing a fixed
  list. For this, the German display names were extracted from
  `SettingsViewModel` into the new, shared `HotkeyActionDisplayNames` (Core,
  Models).
- **Window sizes:** `MainWindow` gets `MinWidth="800"`/`MinHeight="500"`, so
  that the layout (toolbar, thumbnail bar, image area, status bar) cannot be
  shrunk to an unusable size. The existing persistence of the window size
  (Phase 1) remains unchanged.
- **Optimize animations:** swipe and thumbnail fade transitions
  (`ImageViewerView.axaml`, `ThumbnailBarView.axaml`) now have explicit easing
  (`CubicEaseOut` for the offset/rotation, `QuadraticEaseOut` for opacity)
  instead of linear default interpolation - same duration, but a noticeably
  smoother motion.
- Manually verified: `dotnet build` (0/0), app starts without errors (started in
  the background, log checked, exited cleanly).
- Tests: 191/191 green, new among them: `ToolbarViewModelTests.ShowHelpCommand_ShowsCurrentHotkeyBindings`
  (checks that a key changed via `SetBinding` actually appears in the help
  overview, not just the default value).

## Phase 18 — Details

- **Clean up code:** searched specifically for `TODO`/`FIXME`/`HACK` markers,
  `Console.Write*` debug output, commented-out code and empty `catch` blocks -
  no findings. `dotnet clean` + full rebuild still confirms 0 warnings/errors.
- **Documentation:** new `README.md` in the project root (what PhotoSorter is,
  prerequisites, build/test/run, project structure, known limitations), linking
  to `TODO.md` and `docs/architecture-decisions.md` instead of duplicating their
  content.
- **Tests:** full suite additionally run in the Release configuration
  (`dotnet test -c Release`), not just Debug.
- **Release:** `dotnet build -c Release` (0/0) and the resulting
  `PhotoSorter.App` binary started directly (without `dotnet run`) and exited
  cleanly - covers differences between the Debug and Release configurations that
  a pure Debug test run would hide. No Git tag/commit created, because the
  repository has no commits yet and creating the first commit is reserved for
  the user. Rationale in `docs/architecture-decisions.md`, item 27.
- Tests: 191/191 green in Debug AND Release.

## Conclusion

All 18 phases from `PhotoSorter Entwicklungsplan.pdf` are implemented, tested
(191 tests, green in Debug and Release) and traceably documented in
`docs/architecture-decisions.md` (27 documented decisions) as well as in this
file. Open, deliberately documented limitations: CR3/RW2 RAW preview (item 22),
trash on platforms without a native trash mechanism (item 18), and the still
missing Git history of the project (item 27).
