# Silo — a free desktop access dock for Windows

![Silo dock](docs/screenshots/dock.png)

**Silo** is a free, frosted-glass dock that lives on the edge of your Windows 10/11 screen.
Move the mouse to that edge and it slides out; move away and it disappears again.
Your everyday apps, groups and folders stay one small mouse move away — no Start menu, no typing,
no desktop full of shortcuts.

> **[Download the installer →](https://github.com/hamir-web/silo-dock/releases/latest)** (`Silo-1.0.0-Setup.exe`, Windows x64)

Built with **.NET 10 + WPF**. **Free** — no account, no ads, no telemetry.

---

## Why Silo exists

Every Windows desktop ends up with the same two problems.

**1. The desktop becomes a wall of shortcuts.** Twenty icons on the left, twenty on the right, and you
still spend a second hunting for the one you want. Icons drift, get renamed, hide behind windows.
Arranging them is a manual chore that never stays tidy.

**2. Nothing you use lives where the mouse actually is.** Reaching for an app means leaving what you
are doing: open the Start menu, type, press Enter. A full taskbar is already crowded, and the system
tray is the last place you want to hunt in.

Silo takes one narrow strip of one screen edge and turns it into the place your tools live.
It is **invisible until you look for it** and **in the way of nothing** the rest of the time.

The design goals, in order:

- **One gesture away.** Moving the mouse to the screen edge is the cheapest action on a desktop —
  Silo is the only launcher that needs nothing more than that.
- **Never in the way.** It collapses into a 12 px handle; it can be hidden on demand, dragged to the
  other edge, or made always visible if you prefer it as a permanent panel.
- **Native, not foreign.** Frosted glass with the real Windows backdrop, your apps' own icons,
  your accent colour — Silo should look like it shipped with the system.
- **Fits your taste.** Theme, transparency, blur, size, spacing, radius, border, shadow, animation
  and speed are all adjustable, including a fully custom colour pair.
- **Free and quiet.** No account, no ads, no telemetry, no background services, no licence key.

---

## What Silo can do

### The dock itself

- Dock to the **left or right** screen edge; auto-hide with an edge handle and slide out on hover,
  or stay **always visible**
- **Frosted glass**: live capture of the desktop behind the dock, blurred and tinted —
  transparency, blur strength, tint colour and border are adjustable
- **Show/hide animation**: Slide, Fade, or Slide + Fade, with a speed slider
- **Themes** with one click: **Silo** (default, orange), **HamirWeb Gold**, **Midnight**, **Emerald**,
  **Violet**, **Sunset**, **Winter** (snow, a Santa hat on the logo and a snowman — decorations
  mirror themselves when you move the dock to the other edge), **Windows accent** (live) and **Custom**
- **Dark / Light / follow-Windows** colour mode
- Fine geometry controls: icon size, dock width, divider thickness, corner radius, border thickness,
  shadow offset / blur / spread / intensity

### Items on the dock

- Add any `.exe` or `.lnk` through the built-in **app picker**
- **Groups** — a fly-out panel next to the dock with several icons inside
- **Sections** — a titled divider that labels a run of icons
- **Drag & drop** reordering: the icon follows the cursor, a gap opens in the right place and it
  bounces into position
- **Lock** an icon (padlock badge) so it can't be dragged or removed by accident
- **Custom icon** per item, or keep the application's native icon
- **Remove from desktop** prompt (ask / always / never) that moves the shortcut to the Recycle Bin —
  never a hard delete
- **Idle awareness**: apps that have been quiet for a while get an **Idle** badge and come back
  to life as soon as they are used again

### Settings

- Live preview inside the settings window — every change is visible immediately
- Tabs ordered by how often you need them:
  **Appearance** (themes, glass, colours, geometry) ·
  **Behavior** (edge, always visible, animation, monitor, start with Windows) ·
  **Applications** (items, icons, groups, sections) ·
  **About** (version, updates, developer links, factory reset)
- **Factory reset** wipes every icon and setting after a confirmation

### Auto update

- Silo checks the GitHub release feed every six hours and shows a small prompt when a newer version
  is available
- The About tab has the toggle, **Check for updates** and one-click **Update now**

---

## Download & install

1. Download `Silo-1.0.0-Setup.exe` from the
   [latest release](https://github.com/hamir-web/silo-dock/releases/latest).
2. Run it. No administrator rights are needed — Silo installs per user into
   `%LOCALAPPDATA%\Programs\Silo\Silo.exe` and adds a Start-menu shortcut.
3. Optional: enable **Start with Windows** in Behavior (a per-user `HKCU\Run` entry).

The installer is self-contained — nothing else to download, no .NET runtime required.

**Requirements:** Windows 10 / 11 (64-bit). The real desktop blur needs Windows 11,
or Windows 10 with transparency enabled.

**Uninstall:** *Windows Settings → Apps → Silo → Uninstall*. Your configuration stays in
`%APPDATA%\HamirWeb\Silo\config.json` unless you delete it yourself.

---

## Using Silo

- **Show it:** move the mouse to the screen edge where the handle lives.
- **Right-click the dock** for the menu: add programs, open settings, add folder / group / section,
  dock on left, dock on right, always visible, start with Windows, display, exit.
- **Reorder:** drag an icon up or down — the rest make room and it lands with a bounce.
- **Lock:** right-click an icon to lock it so it can't be moved or removed.
- **Hide:** leave the mouse for a moment (the delay is adjustable), or turn on **Always visible**
  to keep it open as a panel.
- **Tray icon:** double-click to show the dock; right-click for *Show Dock*, settings and exit.

---

## Build from source

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/) and, for the installer,
[Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
# 1) app       -> dist\win-x64\Silo.exe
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
  WinterArt.cs        winter theme decorations
  Updates.cs          GitHub release check
  Model.cs            config model and store
installer/      Inno Setup script (Silo.iss)
docs/           screenshot, changelog, roadmap
build.ps1       dotnet publish
```

Configuration lives in `%APPDATA%\HamirWeb\Silo\config.json`.

---

## License — free software

Silo is **freeware**: free for personal and business use, free to share, no licence key and no trial.
It is built and given away by [HamirWeb](https://hamirweb.ir). Full terms are in [LICENSE](LICENSE):

- ✔ Free for personal and commercial use, on any number of computers
- ✔ Share the original installer with anyone
- ✘ No reselling, no renaming, keep the HamirWeb attribution
- Provided "as is", without warranty

---

## Roadmap

See [docs/ROADMAP.md](docs/ROADMAP.md). Parked ideas include a curated line-icon set,
per-icon scaling and more.

---

## Credits

- Developed by **HamirWeb** — [hamirweb.ir](https://hamirweb.ir) ·
  Instagram [@hamirweb](https://www.instagram.com/hamirweb)
- Built with .NET and WPF.

**Silo is free — enjoy it. If you need custom Windows tooling, come find us at hamirweb.ir.**
