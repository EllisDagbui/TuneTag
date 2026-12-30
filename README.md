# TuneTag — Automatic Music Identification & Tag Editor for Windows

TuneTag is a native Windows desktop application built with **C#**, **.NET 10 LTS**, and **WPF (MVVM)**. It identifies music files from their audio content using **Chromaprint** acoustic fingerprinting and **AcoustID**, enriches releases via **MusicBrainz WS/2**, fetches cover artwork from **Cover Art Archive**, scores identification certainty transparently, detects filename and tag mismatches, and writes metadata safely via **TagLibSharp** with reversible backups in **SQLite**.

## Architecture

- `TuneTag.sln` — Visual Studio / .NET 10 solution
- `TuneTag/TuneTag.Core` — Domain models, `FormatSupportRegistry`, `ConfidenceScoringEngine`, `MismatchDetector`, `LibraryOrganizerEngine`, and service contracts
- `TuneTag/TuneTag.Infrastructure` — `TagLibMetadataService` (TagLibSharp 2.3.0), `ChromaprintFingerprintService` (`fpcalc.exe`), rate-limited `AcoustIdClient` / `MusicBrainzClient` / `CoverArtArchiveClient`, indexed `SqliteLibraryRepository` (WAL mode + offline cache + backup history), `JsonSettingsStore`, scanner, batch pipeline, and undo restoration service
- `TuneTag/TuneTag.App` — Native Windows WPF desktop UI (Dark Charcoal theme, virtualized `DataGrid`, side-by-side Original vs. Proposed inspector, drag-and-drop import)
- `TuneTag/TuneTag.Tests` — Automated xUnit tests including 100 / 1,000 / 5,000 track performance benchmarks
- `installer/TuneTag.iss` — Inno Setup 6 installer script producing `Release/TuneTag-Setup.exe`
- `.github/workflows/build-windows.yml` — Automated Windows x64 CI build, test, publish, and installer pipeline

## Audio Format Read / Write Support

| Format | Tag Standard | Read | Write | Embedded Artwork | Notes |
| --- | --- | --- | --- | --- | --- |
| MP3 | ID3v2.3 / ID3v2.4 | Full | Full | Yes | Complete metadata & APIC artwork |
| FLAC | Vorbis Comments | Full | Full | Yes | Complete lossless metadata & Picture block |
| M4A | MP4 / iTunes Atoms | Full | Full | Yes | Complete metadata & `covr` artwork |
| OGG | Vorbis Comments | Full | Full | Yes | Complete Vorbis metadata & artwork |
| OPUS | Ogg Opus Comments | Full | Full | Yes | Full support via TagLibSharp 2.3.0 |
| WMA | ASF Attributes | Full | Full | Yes | Complete ASF metadata & `WM/Picture` |
| WAV | RIFF INFO + ID3v2 | Full | **Limited** | No | Many Windows players ignore WAV ID3v2 chunks; TuneTag warns clearly |
| AAC | Raw ADTS Stream | Full | **Read-Only** | No | Raw `.aac` lacks container tag atoms; remux to `.m4a` to write tags safely |

## Requirements for Audio Fingerprinting & Online Lookups

1. **Chromaprint (`fpcalc.exe`)**: Download the official Windows x64 Chromaprint binary from `https://acoustid.org/chromaprint` and place `fpcalc.exe` next to `TuneTag.exe` (or configure its path in **Settings**). TuneTag never uploads your audio files — only compact acoustic fingerprints are sent.
2. **AcoustID API Key (Free)**: Register a free application key at `https://acoustid.org/new-application` and paste it into **Settings → AcoustID API Key**. No API keys are hardcoded in source code.

## Building & Testing on Windows 10 / 11

```powershell
# 1. Restore and build
dotnet restore TuneTag.sln
dotnet build TuneTag.sln -c Release

# 2. Run unit, integration, and 100/1,000/5,000-track performance tests
dotnet test TuneTag/TuneTag.Tests/TuneTag.Tests.csproj -c Release

# 3. Publish self-contained single-file TuneTag.exe (no .NET runtime required on target PC)
dotnet publish TuneTag/TuneTag.App/TuneTag.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o Release

# 4. Build Windows Installer (requires Inno Setup 6)
iscc installer/TuneTag.iss
```

Outputs are generated in `Release/TuneTag.exe` and `Release/TuneTag-Setup.exe`. Pushing to GitHub automatically runs `.github/workflows/build-windows.yml` and publishes both files as downloadable workflow artifacts.
