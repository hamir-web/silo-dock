# Silo v1.0.0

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
