# Changelog

## [0.9.8] - 2026-12-30
- Claude and Codex monitors are replaced by a single AI Usage monitor that detects the services on your PC (existing settings are carried over; refresh interval, time format and header style are now shared)
- AI Usage monitor: the 5h and 1w rows can be hidden, and the "Small" header style now shrinks the title
- AI Usage monitor: added Gemini, showing the Google Antigravity quota (requires the Antigravity CLI `agy`)
- Network: fix External IP not showing when network name is renamed
- Ram: add "show hardware names" for consistency with other monitors
- GPU: add support for intel GPUs, add Watt & Mem counters
- CPU: add Watt counter

## [0.9.7] - 2026-06-29
- Hotkeys have been revamped (The previous settings have been reset)
- Window Cycle hotkey (Only available when Window Monitor is enabled)
- Sync File Dialog supports Explorer tabs

## [0.9.6] - 2026-06-19
- Sync File Dialog with Explorer
- Codex Monitor: Display the expiration date of the reset credit

## [0.9.5] - 2026-06-07
- Added Claude and Codex Monitor to display paid plan usage
- Scrolling with the mouse wheel in the sidebar switches windows when Window Monitor is active and setting to on

## [0.9.4] - 2026-06-05
- Fixed top alignment on secondary monitors
- Fixed DPI scaling placement

## [0.9.3]
- Added a Window Monitor to display and select specific application windows
- Added an option to include the day of the week with dates
- Added an option for no wrap text
- Added the ability to change the order of metrics
- Added the ability to edit metric labels

## [0.9.1]
- Improve Setting window UI
- Modularize the Time section
- Allow customizing module headers (Normal, Small, None)
- Added an option to adjust sidebar margins

## [0.9.0]
Changes from SidebarDiagnostics fork
- Renewed the icons
- Added support for changing icons (Setting -> IconTheme)
- Improved the layout of Setting -> Monitors
    - Added a button to reset customized hardware names
- Improved performance when saving settings
