# GameShow

A Windows desktop launcher with a local collection browser, music player and tray-aware sessions.

## Overview

GameShow brings a searchable collection, local cover images and a ten-track music player into a WPF application. It includes an original animated header, a seven-card game selector and internal confirmation panels.

The included demo catalog contains six fictional entries. The default demo shows names without inspecting or launching a game library. No games, audio, third-party covers or emulator binaries are included.

## Features

- Search by title, platform or genre, with dropdown filters.
- Local JPG and PNG covers, with a marked graphic fallback for missing or invalid images.
- A seven-card selection animation and reduced-motion mode.
- Ten named music slots with play, pause, previous, next, volume, mute and seek controls.
- Optional local emulator profiles, including PCSX2, Dolphin and PCSX.
- Explicit launch confirmation, music pause and restoration from the system tray.
- Child-process tracking, early-exit feedback and timeouts without terminating processes.
- Synthetic tests and safe UI modes that do not inspect game files.

## Tech stack

| Layer | Technologies |
| --- | --- |
| Desktop interface | C#, WPF, Windows Forms notification icon |
| Media | WPF MediaPlayer, local JPG and PNG decoding |
| Process lifecycle | Windows job objects and native process APIs |
| Build | PowerShell, Windows .NET Framework C# compiler |
| Verification | Assert-based C# fixtures, real entry-point UI tests |

## Getting started

Use 64-bit Windows with .NET Framework 4.8, WPF and PowerShell available. The build uses the framework compiler installed with Windows; it does not download dependencies.

From this repository directory, build into a new temporary folder and run the synthetic tests:

```powershell
$demoOutput = Join-Path ([IO.Path]::GetTempPath()) ('GameShowDemo-' + [Guid]::NewGuid().ToString('N'))
.\build.ps1 -OutputDirectory $demoOutput
& (Join-Path $demoOutput 'GameShow.Tests.exe')
```

Omitting `-OutputDirectory` creates a unique folder under the current user's local application data in `GameShowDemo\builds`. The source directory defaults to `$PSScriptRoot`. Existing output directories are rejected, so previous builds are preserved. The build copies only `demo/catalogo.demo.txt` by default.

Generate screenshots without opening a visible window or inspecting a library:

```powershell
Start-Process -FilePath (Join-Path $demoOutput 'GameShow.exe') -ArgumentList '--smoke-test' -WindowStyle Hidden -Wait
```

This writes the collection, narrow collection, track chips, filters, details and selection screenshots beside the executable. The capture uses any local covers and details already present. Add `--capture-folder "entry-folder"` after `--smoke-test` to select the detail card by its catalog folder key. To verify the track selector, tray transitions and harmless child processes through the real entry point:

```powershell
Start-Process -FilePath (Join-Path $demoOutput 'GameShow.exe') -ArgumentList '--ui-fixture-test' -WindowStyle Hidden -Wait
Get-Content -LiteralPath (Join-Path $demoOutput 'ui-fixture.result')
```

Run `GameShow.exe` to explore the demo. `--fixture-ui` provides manual process fixtures, while `--reduced-motion` disables animated transitions. The automated fixture writes `GameShow-playtime-fixture.png` with measured synthetic process time. F5 refreshes the collection and Ctrl+F focuses search. Open the track selector with Enter or Down, move between chips with the arrow keys and pick with Enter or Space. Escape closes the picker.

To use your own catalog, pass its path explicitly with `build.ps1 -CatalogPath <catalog-file>` and a new output directory. Copy the ten-column pipe-separated format in `demo/catalogo.demo.txt`; executable and media paths are relative to each entry's folder. The catalog is copied beside the executable as `catalogo.txt`.

The app remains in demo mode until you supply `--library-root <absolute-local-directory>`. Add `--enable-launch` to enable the internal launch confirmation. Use files you are authorized to access. Rooted catalog paths, traversal and reparse points are rejected. Locating files does not verify installation completeness, media integrity or emulator BIOS requirements.

Optional local assets belong beside the executable: `Covers/<SteamID>.jpg|png` or `Covers/<cover-name>.jpg|png`, `Music/01.wav` through `10.wav` with MP3 alternatives, and `emuladores.tsv` saved through the emulator panel. The app does not download assets. If Windows prevents job-object assignment, only the initial process can be followed and the result states that limitation.

`Details.tsv` is an optional UTF-8 file beside the executable. Use six tab-separated columns with no header: catalog folder key, description, Metascore (`0`–`100`), score source or caveat, controls, and controls source. Leave unavailable fields empty and keep each record on one line. Missing values show as unverified, and duplicate folder keys are excluded. Text attribution stays in the panel. A complete HTTPS URL with a DNS host and no credentials appears as a link. Refresh with F5 after adding or updating the local files. Collection covers use a **2:3** frame (`216 × 324` device-independent pixels). Covers prefer portrait art among matches and preserve the original aspect ratio.

Playtime appears once a tracked process tree has remained active for two seconds and a foreground interval has been confirmed. A monotonic clock counts intervals only between consecutive samples where the foreground window belongs to that tree. An unconfirmed or background sample breaks the interval, and returning to the game starts a fresh interval. Samples are taken about every 50 ms, and gaps above 200 ms are discarded. The measurement includes emulator menus and paused gameplay while the window is in front. Choose most or least time under **Filtros → Orden**. Games without a logged session are listed last in both orders.

The Windows user profile stores playtime in `%LOCALAPPDATA%\GameShow\Playtime`, keyed by the catalog folder field and a unique session ID. Checkpoints are saved atomically after validation and every five seconds of confirmed foreground time, with a final save at a normal exit, timeout or GameShow close. After a crash, only the last committed checkpoint is recovered. If Windows cannot attach the process tree, query the foreground process or follow a handoff outside the tree, unobserved time is omitted. Test modes use isolated storage and an injected foreground check, or skip history altogether.

## Project structure

`UI.cs` contains the window, internal panels, tray integration and safe entry-point modes. `Catalog.cs` handles catalog parsing, path validation and emulator profiles. `Artwork.cs` reads local covers and draws the fallback. `Music.cs` provides playback controls, `Session.cs` tracks processes, and `Playtime.cs` stores confirmed session checkpoints. `IconBuilder.cs` creates the original application icon during the build. `Tests.cs`, `RuntimeFixtures.cs` and `ProcessFixture.cs` contain synthetic checks. `demo/` holds the fictional catalog, and `build.ps1` compiles the application and test executables.

## Languages

The interface includes Spanish text alongside English source names, test messages and documentation. This README is written in English.

---

A project in [Javier Sepúlveda's portfolio](https://github.com/jsk11L).
