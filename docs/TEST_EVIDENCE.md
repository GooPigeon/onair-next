# Verification evidence — 2026-12-04

Local test environment: Windows x64; .NET SDK 10.0.401; .NET / Windows Desktop runtime 10.0.12. No real Bangumi account token was used.

## Final results

| Check | Verified outcome |
| --- | --- |
| Release solution build | Succeeded, 0 warnings / 0 errors |
| Core/offline suite | 36 passed, 0 failed |
| Actual Bangumi public API integration | 3 passed, 0 failed: calendar; subject + episodes; search |
| Combined core + live run | 39 passed, 0 failed |
| WPF graphical / local media smoke suite | 17 passed, 0 failed |
| Same suite using published self-contained executable | 17 passed, 0 failed |
| Tracked-source secret/personal-path/artifact pattern check | Passed after review; no detected secret/personal data in publication surface |
| Antivirus engine | Not verified: local Microsoft Defender command failed with `0x80004005` / exit 2 |

Core coverage includes schema checks, atomic replacement and corruption recovery, backup merge precedence, all collection/episode state mappings, fractional episode ordering, same-kind mark-through, OP/SP exclusion from normal episode counts, URL and malformed-token guards, request body/type encoding, pagination, auth separation, HTTP errors, cancellation, 100-ID batch limits, partial sync checkpoints and successful completion. Invalid null API responses are rejected safely.

Graphical checks create actual WPF windows with synthetic records, exercise navigation/filtering, save and reload metadata and episode state, verify tag deduplication, mark/clear episodes, switch theme and reload the preference, test minimum width, verify DPAPI round-trip and absence of plaintext, and actually open/pause/resume a generated local silent WAV through Windows MediaElement. They do not claim universal video codec compatibility.

## Iteration history

1. Initial build encountered build-worker restrictions; a single-worker build completed successfully. 32 core checks and 15 graphical/media checks passed.
2. Visual inspection found custom implicit styles overriding native Fluent styles and navigation glyphs using the wrong font. Fixed style inheritance and glyph font. Real public API requests passed after using the application's declared User-Agent.
3. Fixed collection title substitution, malformed token input, persistent appearance and single-instance handling. One rebuild failed because prior test windows still held the DLL; closing only the test app windows resolved the lock. The retry built with 0 warnings/errors; 33 core and 17 graphical/media checks passed.
4. Added malformed API response handling, separate local/cloud progress display and correct special/OP episode counting. The final combined suite passed 39 checks; graphical and published-executable suites passed 17 each.
5. Publication audit found a synthetic `example.com` credential-URL test string matching the email detector. Replaced it with a localhost-only fixture; source scan then passed. No real email or credential was found.
6. Packaging review found that single-file publishing did not automatically include the runtime license texts. Build packaging now explicitly retains the exact restored runtime-pack notices.

## Evidence files

- [Core + actual API test output](evidence/core-tests.txt)
- [Published executable UI/media test output](evidence/ui-smoke.txt)
- [Dark theme capture](images/settings-dark.png)
- [Episode view capture](images/episodes-light.png)

Captures are WPF visual-tree renders, using the matching opaque light/dark base for the DWM-managed Mica surface; they omit native window chrome. They contain synthetic test data only. The external Windows UI automation helper failed during state capture, so mouse/keyboard automation of the normal window is **not** reported as passed. The application was launched normally and its own graphical harness ran successfully.

## Not verified

Real-account authorization/write, OAuth flows (not implemented), actual video codec matrix, screen-reader operation, multi-monitor DPI changes, installer/Store deployment, code signing and remote GitHub Actions execution are not covered by the local results above. The repository includes CI configuration; its outcome must be checked separately after publication.
