# Silo v1.0.0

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
