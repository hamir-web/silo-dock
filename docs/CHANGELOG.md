# Silo v1.0.0

- Divider under the Silo logo now has 5px clearance above and below.
- The divider above the + button now uses the accent colour (same as every other divider) and follows Divider thickness.

- Screen section: monitors are a borderless horizontal table (name left, Select button right, section title above).
- Applications list: two columns — icon + name on the left, three icon action buttons (icon, rename, remove) on the right.
- Dock: 5px gap between sections; the Silo logo sits in its own fixed section with a divider.

- About tab: Factory reset action (wipes items + settings after confirmation).
- Settings: toggle and monitor buttons are now compact pills instead of full-width bars.

- Auto update: About tab now shows the current version, an auto-update toggle, a Check for updates button and a one-click Update now flow (downloads the latest Setup from GitHub releases and starts it). New versions are detected automatically every 6 hours and announced with a prompt.

- Reverted dock icons to native Windows / application icons; the line icon set is parked in docs/ROADMAP.md.
- Added show/hide animation style (Slide, Fade, Slide + Fade) with the existing speed slider.
- Settings tabs reordered by priority and merged: Appearance, Behavior (now includes screen + startup), Applications, About.

# HamirDock v0.3.4

- Root WPF panels no longer paint over native DWM Desktop Acrylic.
- Removed full-window DropShadowEffect offscreen rendering.
- Clear application-owned Win32 window region (SetWindowRgn HRGN=NULL) to avoid clipping DWM material.
- Reapply source transparency after Loaded.
- No changes to application model, drag/drop, groups or app picker.
- **Windows visual verification still needed.**
