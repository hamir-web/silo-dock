# Silo — a free desktop access dock for Windows

**Silo** (formerly *HamirDock*) is a glassy edge dock for Windows 10/11: it sits on the side of your screen,
expands when you hover, and keeps your everyday apps, groups and folders one small mouse move away.
Built with **.NET 10 + WPF**. **100% free** — no account, no ads, no telemetry.

> **[Download the installer →](https://github.com/hamir-web/silo-dock/releases/latest)** (`Silo-1.0.0-Setup.exe`, Windows x64)

![Silo dock](docs/screenshots/dock.png)

---

## License — free software

Silo is **freeware**: free for personal and business use, free to share, no licence key and no trial.
It is built and given away by [HamirWeb](https://hamirweb.ir) to reach new users who might need
custom Windows software. Full terms are in [LICENSE](LICENSE):

- ✔ Free for personal and commercial use, on any number of computers
- ✔ Share the original installer with anyone
- ✘ No reselling, no renaming, keep the HamirWeb attribution
- Provided "as is", without warranty

---

## Features

**Dock**
- Docks to the **left or right** screen edge, auto-hides and slides back on hover (with an edge handle)
- **Frosted glass** look: real DWM desktop backdrop blur, adjustable transparency, blur strength, tint and border
- **Themes**: Silo (default, orange), HamirWeb Gold, Midnight, Emerald, Violet, Sunset, Windows accent (live), Custom
- Dark / Light / follow-Windows colour mode
- Adjustable **icon size**, dock width, divider thickness, outer corner radius, border thickness, shadows
- **Show / hide animation**: Slide, Fade or Slide + Fade, with a speed slider

**Items**
- Add any `.exe` or `.lnk` with the built-in **app picker**
- **Groups** (fly-out panel next to the dock) and **Sections** (titled separators)
- Reorder by **drag & drop** — the icon follows the cursor, other icons open a gap, and it bounces into place
- **Lock** an icon (padlock badge) so it cannot be dragged or removed by accident
- **Remove from desktop** prompt (ask / always / never) with optional shortcut cleanup — sent to the Recycle Bin, never hard-deleted
- **Custom icon** per item (`Icon…` button in Applications), or use the app's native icon

**Idle**
- Apps that were idle for a while are dimmed with an **Idle** badge and come back to life when they are used again

**Auto update**
- Checks the GitHub release feed automatically (every 6 hours) and shows a prompt when a newer version is out
- About tab: auto-update toggle, **Check for updates** and one-click **Update now**

**Settings**
- Live preview panel inside the settings window
- **Factory reset** in About: wipes every icon and setting after a confirmation
- Tabs by priority: **Appearance**, **Behavior** (position, visibility, animation, screen, startup), **Applications**, **About**

| Appearance | Behavior |
|---|---|
| ![Appearance](docs/screenshots/settings-appearance.png) | ![Behavior](docs/screenshots/settings-behavior.png) |

---

## Install

1. Download `Silo-1.0.0-Setup.exe` from the [latest release](https://github.com/hamir-web/silo-dock/releases/latest).
2. Run it. No administrator rights are needed — Silo installs per user into
   `%LOCALAPPDATA%\Programs\Silo\Silo.exe`.
3. OPTIONAL: enable **Auto load with Windows** from the settings (per-user `HKCU\Run` entry).

The installer is a self-contained Windows x64 `.exe` — no .NET runtime required.

Requirements: **Windows 10 / 11 (64-bit)**. Translucent glass needs Windows 11 (or Windows 10 with transparency enabled).

Uninstall: *Windows Settings → Apps → Silo → Uninstall*. Your configuration stays in
`%APPDATA%\HamirWeb\HamirDock\config.json` unless you delete it yourself.

---

## Build from source

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/) and (for the installer) [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
# 1) app  -> dist\win-x64\Silo.exe
powershell -ExecutionPolicy Bypass -File build.ps1

# 2) installer -> release\Silo-1.0.0-Setup.exe
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" installer\Silo.iss
```

Project layout:

```
src/            C# WPF application (.NET 10, single-file publish)
  DockWindow.cs       the dock window, tiles, animation, drag & drop
  SettingsWindow.cs   settings UI and live preview
  GlassUi.cs / GlassImage.cs / NativeBackdropHost.cs   glass, blur, backdrop
  IconShapes.cs       built-in vector glyphs
  Model.cs            config model and store
  IconBank.cs         experimental line-icon generator (parked, see docs/ROADMAP.md)
installer/      Inno Setup script (Silo.iss)
docs/           screenshots, changelog, roadmap
build.ps1       dotnet publish
```

Config lives in `%APPDATA%\HamirWeb\HamirDock\config.json` (kept under the historical `HamirWeb\HamirDock` path so
existing users keep their settings across the rename).

---

## Roadmap

See [docs/ROADMAP.md](docs/ROADMAP.md). Parked ideas include a curated line-icon set, per-icon scaling, and more.

---

## Credits

- Developed by **HamirWeb** — [hamirweb.ir](https://hamirweb.ir) · Instagram [@hamirweb](https://www.instagram.com/hamirweb)
- Experiment credits: line-icon prototypes used Arcticons (CC BY-SA 4.0) — not shipped in v1.0.0.
- Built with .NET and WPF.

**Silo is free — enjoy it. If you need custom Windows tooling, come find us at hamirweb.ir.**
