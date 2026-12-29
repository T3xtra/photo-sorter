# PhotoSorter

A desktop app for quickly sorting large photo collections with the keyboard:
look at a photo, press an arrow key, and it goes to one of up to four target
folders (or the trash). Runs on Windows, macOS and Linux, built with Avalonia
and .NET.

- Zoom, fullscreen and unlimited undo
- RAW files in full quality, plus HEIC, AVIF and all common formats
- Files are only moved once you confirm
- Your session is saved automatically and restored on the next start
- Configurable hotkeys
- English and German user interface: follows the system language, can be changed
  under Settings → General

## Download

Ready-to-run packages for Windows, macOS (Intel & Apple Silicon) and Linux are
available in the
["latest" release](https://github.com/T3xtra/photo-sorter/releases/tag/latest).
It is rebuilt automatically on every push to `main`
(`.github/workflows/release.yml`).

The packages are self-contained (no .NET installation needed) and not signed
with a paid certificate, so on first start:

- **Windows**: SmartScreen warns about the `.exe`. Choose "More info" →
  "Run anyway".
- **macOS**: Gatekeeper reports that Apple cannot check the app for malicious
  software. This affects **every** app downloaded from the internet that is not
  notarized by Apple and does not mean the package is broken. Notarization
  requires a paid Apple Developer membership, which this project deliberately
  does without (see
  [docs/architecture-decisions.md](docs/architecture-decisions.md), item 33).
  To open it, right-click `PhotoSorter.app` → "Open" and confirm. If that is not
  enough (newer macOS versions), also click "Open Anyway" at the bottom of
  System Settings → Privacy & Security. macOS then remembers this for that
  build.
- **Linux**: run `chmod +x PhotoSorter.App` if the executable permission got
  lost while unpacking.

## Supported formats

- **Standard:** JPEG, PNG, WebP, BMP, TIFF, GIF, HEIC/HEIF, AVIF, JPEG XL, JPEG 2000
- **RAW:** Sony (ARW, SR2, SRF), Canon (CR2, CR3, CRW), Nikon (NEF, NRW),
  Fujifilm (RAF), Adobe (DNG), Olympus (ORF), Panasonic (RW2, RAW), Pentax
  (PEF), Samsung (SRW), Leica (RWL), Hasselblad (3FR), Epson (ERF), Phase One (IIQ)

Portrait photos are automatically shown upright based on the orientation stored
by the camera; the files themselves are not changed.

## Known limitations

- RAW files first show the preview embedded in the file. If it is smaller than
  the sensor image (e.g. on many Sony cameras), the app automatically replaces
  it with the fully developed image. This takes about 1–2 seconds for the first
  image; the next and previous five images are preloaded in the background (see
  [docs/architecture-decisions.md](docs/architecture-decisions.md), item 40).
- On platforms without a native trash mechanism (e.g. Linux without a desktop
  trash helper), "trash" deletes files permanently instead of moving them to a
  trash folder (see item 18).

## Usage and contributing

You are welcome to download and use PhotoSorter and to fork it on GitHub.
Please ask before redistributing it elsewhere: the project has no open-source
license, and the copyright remains with the author.

Contributions are welcome! Report bugs and suggest ideas in an
[issue](https://github.com/T3xtra/photo-sorter/issues), or open a pull request.
For larger changes, please open an issue first. Pull requests should include
tests and pass `dotnet test`. By submitting one, you agree that your
contribution may be used, changed and distributed as part of PhotoSorter.

## Building, testing, running

Requires the .NET 10 SDK (see `global.json`).

```bash
dotnet build                              # debug build of all three projects
dotnet test                               # xUnit tests
dotnet run --project src/PhotoSorter.App  # start the app
```

Append `-c Release` to `build`/`test`/`run` for a release configuration.

To build packages locally (runs the tests first):

```bash
make package          # self-contained package for the current platform in dist/
make package-all      # packages for all four platforms (win-x64, osx-x64, osx-arm64, linux-x64)
```

## Project structure

| Project | Contents |
|---|---|
| `src/PhotoSorter.Core` | Models, services, view models – free of Avalonia dependencies and therefore testable without a UI |
| `src/PhotoSorter.App` | Avalonia views, composition root, platform-specific service implementations (file dialogs, UI thread dispatching) |
| `tests/PhotoSorter.Tests` | xUnit tests for Core (view models, services, models) with fake test doubles, plus headless window tests (Avalonia.Headless) |

The architecture in brief: strict MVVM (CommunityToolkit.Mvvm), dependency
injection via `Microsoft.Extensions.DependencyInjection`, and every service
dependency behind an interface. Details and the reasoning behind every
non-trivial decision are in
[docs/architecture-decisions.md](docs/architecture-decisions.md);
[TODO.md](TODO.md) lists the 18 completed development phases.

The project is based on the three (German) specification documents in the
project root (`PhotoSorter – Software Design Document (Version 1.0).pdf`,
`PhotoSorter – UI & UX Design.pdf`, `PhotoSorter Entwicklungsplan.pdf`).

## Configuration & data

Settings, the automatic session backup and the logs are stored in the
platform's application data directory (e.g. macOS:
`~/Library/Application Support/PhotoSorter/`, Windows: `%AppData%/PhotoSorter/`).
