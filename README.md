# STS Crosshair

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)
![WPF](https://img.shields.io/badge/WPF-Windows%20Desktop-0078D4)
![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-555555)
![License](https://img.shields.io/badge/license-MIT-green)

A lightweight crosshair overlay for Windows games — fully customizable,
modern black & white GUI, EN / RU / DE.

![STS Crosshair](docs/screenshots/main.png)

## Features

- **Works over any game** — transparent click-through overlay in
  borderless / windowed-fullscreen (no injection, anti-cheat safe)
- **Fully customizable crosshair** — dot, four lines, circle, X lines,
  outline, plus **per-side line tuning** and **image crosshairs**
  (import a PNG, scale it, optionally tint it)
- **Color & opacity** — swatches, custom RGB/hex picker, outline for
  visibility on bright scenes
- **Any position** — drag it on screen, X/Y sliders, snap-to-center,
  multi-monitor support
- **20 built-in presets** + your own saved crosshairs, favourites,
  search, rename/duplicate/delete
- **Share codes** — send a crosshair to a friend as an `STS1:…` code
  (includes images & per-side settings)
- **Per-game profiles** — auto-apply a crosshair when a game's exe is focused
- **Custom hotkeys** — rebind show/hide, `Alt+1…5` for favourite presets
- **Animated background**, glowing Orbitron UI, STS icon — made by *st.qr*
- **Auto updates** from GitHub releases (daily check, one-click install)

## Install

**Recommended:** download `STS-Crosshair-Setup-*.exe` from the
[latest release](https://github.com/ssttqqrr/sts-crosshair/releases/latest)
and run it — per-user install (no admin), Start-menu + Desktop shortcuts,
includes an uninstaller.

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
GitHub release at most once a day — or anytime via **Check now** in Overlay
settings or the tray menu. If a newer version exists it asks, downloads the
release's `STS Crosshair.exe`, swaps itself, and restarts.

> **Note on private repos:** anonymous update checks can't see private
> releases. For this private repo, set the `STS_UPDATE_TOKEN` environment
> variable to a fine-grained token with Contents:read access (or flip the
> repo public when you're ready to share it more broadly).

## Games note

Use **borderless / windowed fullscreen** in games that support it —
exclusive-fullscreen titles can cover the overlay. If a game runs elevated
(as administrator), run STS Crosshair as administrator too.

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

Installer (Inno Setup 6):

```
ISCC.exe Installer\STS-Crosshair.iss
```

## Privacy

Everything is local: presets, profiles, settings and images live in
`%AppData%\STS Crosshair\`. The only network traffic is the optional update
check to GitHub. No accounts, no telemetry.

## License

MIT — see [LICENSE](LICENSE). Made by **st.qr**.
