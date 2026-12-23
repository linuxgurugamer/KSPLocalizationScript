# Phase 10.3 — Project settings

The GUI has a persistent project root bar, native folder picker, recent projects (up to ten), and named profiles in Settings. Open validates the directory; Load selected profile restores its options. Save profile replaces a profile with the same case-sensitive name. Delete removes settings only, not project files. Profiles store prefix, output directory, language, rules and INI paths; operation-specific options and execution are deferred to later phases. Paths other than root are stored as entered.

Theme and normal window dimensions are persisted in LocalApplicationData/KSPLocalizer/gui-settings.json. Settings are replaced via a temporary file in the same directory. Unreadable settings are preserved and saving is disabled until the file is repaired or renamed and the GUI restarted. Concurrent GUI instances are not coordinated.

Manual checks: open a valid directory, reject a nonexistent directory, browse/cancel, save two profiles with distinct options, switch profiles, restart and verify last saved profile/theme/window dimensions, clear recent history, delete a profile, revisit Settings repeatedly, and verify a malformed settings file is not overwritten. Run the existing CLI regression suite unchanged.
