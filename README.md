# STS CROSSHAIR

![version](https://img.shields.io/badge/version-1.2.18-brightgreen)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)
![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-555555)
![License](https://img.shields.io/badge/license-MIT-green)

**A lightweight crosshair overlay for Windows games — perfectly centered at
any resolution, including stretched modes like 1440×1080, 1920×1440,
1080×1080 and 1440×1400.**

Fully customizable crosshairs, per-game profiles, share codes and auto
updates — in a modern animated black & white GUI (EN / RU / DE).

*Made by **st.qr**.*

![STS Crosshair main window](docs/screenshots/main.png)

## Features

**Crosshair**
- Dot, four lines, circle, X lines and outline — every size, gap and
  thickness adjustable live, with a glowing preview (2× zoom + switchable
  black & white preview scenes: Dark, Bright, Blank Black, Blank White,
  Aim Range, City, Forest, Arena, DayZ and a real 3D Range)
- **Per-side tuning** — different length/gap/thickness for each direction
- **Image crosshairs** — import a PNG/JPG, scale it, optionally tint it
- **Draw your own** — freehand drawing pad; the preview expands while you draw
- Any color + opacity, outline for visibility on bright scenes
- **Always centered** — DPI-correct overlay sizing and automatic re-fitting
  when you switch resolutions; drag-to-position, X/Y sliders, multi-monitor

**Presets & sharing**
- 32 built-in presets in a thumbnail gallery (incl. CS2-style micro/dot
  crosshairs) — click to apply
- Save your own, star favourites (pinned first, `Alt+1…5` hotkeys),
  search, rename, duplicate, delete
- **Share codes** (`STS1:…`) — send your exact crosshair to a friend,
  images and per-side settings included

**Profiles & hotkeys**
- **Per-game profiles** — auto-apply a crosshair when a game's exe is focused
- Rebindable show/hide hotkey (default `Alt+F8`), favourite preset hotkeys
- Tray icon, start-with-Windows, window position remembered

**Interface & updates**
- Big 16:9 two-column GUI with animated background, glowing sliders,
  pill switches and the Orbitron display font
- English / Русский / Deutsch, switchable live
- **Auto updates** from GitHub releases — daily check, one-click install

![Preset gallery](docs/screenshots/presets.png)

## Install

**Recommended:** download `STS-Crosshair-Setup-*.exe` from
[the latest release](https://github.com/ssttqqrr/sts-crosshair/releases/latest)
and run it — per-user install (no admin), Start-menu + Desktop shortcuts,
includes an uninstaller. The installer is **self-contained**: the .NET
runtime is bundled, so nothing else needs to be installed first.

Portable option: grab `STS Crosshair.exe` from the release and double-click
it anywhere. Requires the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).

## Controls

| Key / action | What it does |
|---|---|
| `Alt+F8` (rebindable) | Show / hide overlay |
| `Alt+1` … `Alt+5` | Apply favourite presets 1–5 |
| Uncheck *Lock position* | Drag the crosshair anywhere on screen |
| Right-click a preset | Favourite, duplicate, rename, delete |
| Close window | Minimizes to tray (right-click tray icon → Exit) |

## Auto updates

With *Check for updates* enabled (default), STS checks this repo's latest
GitHub release at most once a day — or anytime via the prominent
**Check now** button in Overlay settings or the tray menu. If a newer
version exists it asks, downloads the release's `STS Crosshair.exe`,
verifies it against the release's `SHA256SUMS.txt`, swaps itself, and
restarts. A checksum mismatch aborts the update before anything is written.

> **Note on private repos:** anonymous update checks can't see private
> releases. For this private repo, set the `STS_UPDATE_TOKEN` environment
> variable to a fine-grained token with Contents:read access (or flip the
> repo public when you're ready to share it more broadly).

## Games note

Use **borderless / windowed fullscreen** in games that support it —
exclusive-fullscreen titles can cover the overlay. If a game runs elevated
(as administrator), run STS Crosshair as administrator too. No injection or
hooks are used, so the overlay itself won't trip anti-cheat.

## Build from source

Requires the .NET 8 SDK:

```
dotnet build -c Release
```

Single-file portable exe (needs .NET 8 Desktop Runtime):

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish-fx
```

Standalone folder build (no runtime needed):

```
dotnet publish -c Release -r win-x64 --self-contained true -o publish-sc
```

Installer (Inno Setup 6, per-user with uninstaller):

```
ISCC.exe Installer\STS-Crosshair.iss
```

To publish an update: bump `<Version>` in the csproj, create a GitHub
release tagged `vX.Y.Z`, and attach `STS Crosshair.exe` (exact name) plus
the setup exe.

## Privacy

Everything is local: presets, profiles, settings and images live in
`%AppData%\STS Crosshair\`. The only network traffic is the optional update
check to GitHub. No accounts, no telemetry.

## License

MIT — see [LICENSE](LICENSE). Made by **st.qr**.
