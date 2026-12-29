# Silo — Future development backlog

## Icon style (parked)
- Line/outline icon set for dock items ("Silo icons" mode) was removed from the UI on 2026-12-29 because the
  generated set looked bad next to native app icons.
- Revisit with a curated line-icon set (Arcticons CC BY-SA 4.0 / Lucide style) that covers every app the user
  actually docks, plus a per-item override.
- The experimental `IconBank` generator and `Config.IconStyle` field are kept in the source tree (unused,
  default "Native") so the work can be resumed without rebuilding the generator.
