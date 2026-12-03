# Changelog

## 0.3.0 — 2026-12-04

First public candidate, produced through repeated local build/test cycles.

- Rebuilt onAir's calendar, subject search, five-state collection and episode tracking workflows with current Bangumi APIs.
- Added native WPF Fluent controls, light/dark/system theme, system chrome, keyboard navigation and persistent appearance preferences.
- Added local-first storage, atomic backups, recovery, JSON import/export and explicit account-targeted synchronization.
- Added encrypted optional token storage and separate public/authenticated request paths.
- Added local media playback, seek, volume, pause/resume and manually entered HTTPS source links.
- Fixed native styles being overridden by spacing styles, missing navigation glyphs, and unreadable transparent test captures.
- Fixed library title substitution, progress counting of special/OP/ED episodes, malformed token input and invalid API response handling.
- Added synchronization checkpoints for partial failures, schema validation, isolated graphical/media smoke tests, CI and release packaging.

### Earlier local iterations (not separate published releases)

- Initial iteration: application behavior recovery; first native implementation; 32 core and 15 graphical/media checks passed.
- Second iteration: verified real public calendar/search/subject/episode APIs; repaired Fluent style inheritance.
- Third iteration: improved persistence, title display, token validation and graphical evidence; 33 core and 17 graphical/media checks passed before final hardening.
