# PhotoSorter

Ein Avalonia/.NET-Desktop-Werkzeug, um große Fotosammlungen per Tastatur
zügig in zwei Zielordner (rechts/links, wahlweise mit Papierkorb) zu
sortieren. Bildanzeige, Zoom, Undo, Projektdateien, RAW-Vorschau und
konfigurierbare Hotkeys sind vollständig implementiert (siehe [TODO.md](TODO.md)
für den Stand aller 18 Entwicklungsphasen).

Grundlage sind die drei Spezifikationsdokumente im Projektwurzelverzeichnis
(`PhotoSorter – Software Design Document (Version 1.0).pdf`,
`PhotoSorter – UI & UX Design.pdf`, `PhotoSorter Entwicklungsplan.pdf`).
Wo die Umsetzung bewusst davon abweicht oder sie konkretisiert, ist das in
[docs/architecture-decisions.md](docs/architecture-decisions.md) dokumentiert und begründet.

## Voraussetzungen

- .NET 10 SDK (siehe `global.json`)

## Bauen, testen, starten

```bash
dotnet build                              # Debug-Build aller drei Projekte
dotnet test                               # xUnit-Tests
dotnet run --project src/PhotoSorter.App  # Anwendung starten
```

Für eine Release-Konfiguration `-c Release` an `build`/`test`/`run` anhängen.

## Paketieren / Ausprobieren

Fertige, direkt startbare Pakete für Windows, macOS (Intel & Apple Silicon)
und Linux gibt es ohne eigenen Build im
[„latest"-Release](https://github.com/T3xtra/photo-sorter/releases/tag/latest)
dieses Repositories – er wird bei jedem Push auf `main` automatisch neu
gebaut (`.github/workflows/release.yml`).

Für ein lokales Paket der eigenen Plattform genügt ein Befehl:

```bash
make package          # baut ein self-contained Paket für die aktuelle Plattform nach dist/
make package-all       # baut Pakete für alle vier Plattformen (win-x64, osx-x64, osx-arm64, linux-x64)
```

`make package` führt vorher automatisch die Tests aus. Die Pakete sind
self-contained (keine .NET-Installation auf dem Zielrechner nötig) und
enthalten keine Code-Signatur, daher beim ersten Start:

- **Windows**: SmartScreen warnt bei der `.exe` – „Weitere Informationen" →
  „Trotzdem ausführen".
- **macOS**: Beim ersten Start meldet Gatekeeper „Apple kann nicht prüfen,
  ob diese App schädliche Software enthält". Das betrifft **jede** aus dem
  Internet heruntergeladene, nicht Apple-notarisierte App (nicht nur
  PhotoSorter) und ist keine Fehlermeldung, die auf ein defektes Paket
  hindeutet – Notarisierung erfordert eine kostenpflichtige Apple-Developer-
  Mitgliedschaft, die für dieses Projekt bewusst nicht eingerichtet ist
  (siehe `docs/architecture-decisions.md`, Punkt 33). Lösung: Rechtsklick
  auf `PhotoSorter.app` → „Öffnen" und im Dialog bestätigen; reicht das
  nicht (neuere macOS-Versionen), zusätzlich unter Systemeinstellungen →
  Datenschutz & Sicherheit ganz unten „Trotzdem öffnen" anklicken. Danach
  merkt sich macOS die Freigabe für genau diesen Build dauerhaft.
- **Linux**: `chmod +x PhotoSorter.App` falls die Ausführungsrechte beim
  Entpacken verloren gehen.

## Unterstützte Formate

- **Standard:** JPEG, PNG, WebP, BMP, TIFF, GIF, HEIC/HEIF, AVIF, JPEG XL, JPEG 2000
- **RAW:** Sony (ARW, SR2, SRF), Canon (CR2, CR3, CRW), Nikon (NEF, NRW),
  Fujifilm (RAF), Adobe (DNG), Olympus (ORF), Panasonic (RW2, RAW), Pentax
  (PEF), Samsung (SRW), Leica (RWL), Hasselblad (3FR), Epson (ERF), Phase One (IIQ)

Hochformatfotos werden anhand der Kameraangabe in der Datei automatisch richtig
herum angezeigt; die Dateien selbst bleiben unverändert.

## Projektstruktur

| Projekt | Inhalt |
|---|---|
| `src/PhotoSorter.Core` | Models, Services, ViewModels – frei von Avalonia-Abhängigkeiten, daher ohne UI testbar |
| `src/PhotoSorter.App` | Avalonia-Views, Composition Root, plattformspezifische Service-Implementierungen (Dateidialoge, Papierkorb, UI-Thread-Dispatch) |
| `tests/PhotoSorter.Tests` | xUnit-Tests für Core (ViewModels, Services, Modelle) mit Fake-Testdoubles, dazu Fenstertests ohne Bildschirm (Avalonia.Headless) |

Architektur in Kürze: strikt MVVM (CommunityToolkit.Mvvm), Dependency
Injection über `Microsoft.Extensions.DependencyInjection`, jede Service-
Abhängigkeit hinter einem Interface. Details und die Begründung jeder
nicht-trivialen Entscheidung stehen in
[docs/architecture-decisions.md](docs/architecture-decisions.md).

## Konfiguration & Daten

Einstellungen, die automatische Sitzungswiederherstellung und die Logs
liegen plattformabhängig unter dem Anwendungsdatenverzeichnis (z. B. macOS:
`~/Library/Application Support/PhotoSorter/`, Windows: `%AppData%/PhotoSorter/`).

## Bekannte Einschränkungen

- Bei RAW-Dateien erscheint sofort die in der Datei eingebettete Vorschau.
  Ist diese kleiner als das Sensorbild (z. B. bei vielen Sony-Kameras),
  ersetzt die App sie automatisch durch das voll entwickelte Bild. Beim
  ersten Bild dauert das ca. 1–2 Sekunden, die nächsten und vorherigen fünf
  Bilder werden im Hintergrund vorgeladen – siehe
  [docs/architecture-decisions.md](docs/architecture-decisions.md), Punkt 40.
- Auf Plattformen ohne systemeigenen Papierkorb-Mechanismus (z. B. Linux
  ohne Desktop-Trash-Helper) löscht "Papierkorb" endgültig statt in einen
  Papierkorb zu verschieben – siehe Punkt 18.
