# Source artifact and recovered behavior

## Identification

Input: `on_air_201209121322(1).air`, a ZIP-format Adobe AIR package.

SHA-256: `bba7899f7d2646ba87d41db34462cb95e2ce6263596557752293d619b9b90efb`

The package descriptor identifies `onAir`, version `0.1.4`, AIR namespace `3.1`, main entry `onAir.swf`, original transparent non-resizable 885 × 560 window. The descriptor names Sai / Sai / bangumi.tv. SWF metadata records 2012-09-12. This matches the [official onAir desktop client page](https://bangumi.tv/onair).

The archive contains 16 files: the MIME marker; descriptor/hash/signatures; 9 PNG icons; `onAir.swf`; `player/MariSaiPlayer.swf`; `player/player.html`. There is no EXE, DLL, private-key file, user database or license file in the input archive. The package was never installed or executed.

## Method

1. Enumerated the archive, read its descriptor, computed SHA-256 and inspected the HTML wrapper.
2. Decompressed SWF data and inspected strings.
3. Used JPEXS FFDec 26.6.0 `-export script` to inspect the main SWF's 959 script units, focusing on application-owned `onAir`, `win/favbox`, `win/epTipBox`, `win/setting`, and utility classes. Framework-generated code is a large portion of the output.
4. Traced visible state labels, persistent storage, endpoint construction, and playback/update paths without executing them.
5. Reimplemented data models, API client, storage and interface in C# without copying the old implementation, resources or decompiled files into the deliverable.

## Evidence and mapping

Line references below are to local JPEXS-generated `scripts/onAir.as` unless a different file is given. They allow the inspection to be reproduced with the supplied artifact; these decompiled files are intentionally not published.

| Recovered behavior | Evidence | New behavior |
| --- | --- | --- |
| Password login and saved session | `initSession` ~933, `login` ~1099, `lcLogin` ~1119 | Optional personal access token, HTTPS only, Windows DPAPI; no password collection |
| Today's and weekly calendar | `getDayId` ~1334, `lcCalendar` ~3339, `/calendar` ~3377 | Weekly filter, live public calendar, offline cache |
| Watching collection | `/user/{username}/collection` ~3907 | All five collection states with local filtering and explicit cloud pull |
| Search and pages of 20 | `search/subject` ~4871, ~5076 | Current POST search, type selection, 20-result pagination |
| Large subject information | `loadSubjectInfo` ~1978, `/subject/{id}` ~2351 | Subject metadata and summary; cached when collected |
| Related website sections | ~2384–2411 | HTTPS browser links for discussion, characters, episodes, reviews and staff |
| Collection status, rating, tags, comment | `win/favbox.as` labels ~685–1349; update ~4569 | Native editable controls, local save, explicit upload, privacy field |
| Episode queue/watched/drop/remove | `getEpStatusName` ~2581; `setEpStatus` ~2624 | Four episode states with persisted pending changes |
| Mark watched through an episode | `setEpStatus` special case 4 ~2663 | Explicit action; restricted to same episode kind |
| Online playback | `playOnline` ~4680; `island.php` ~4690; SWF launch ~4740 | Local Windows media playback and manually entered HTTPS links |
| Download label | `win/epTipBox.as` ~571 | Not restored; no confirmed working download action in inspected handler |
| Image cache in SQLite | cache paths ~743, database ~3645 | No bundled covers; public calendar and collected metadata in JSON |
| Tray / minimize | `initSysMenu` ~964, `minApp` ~1038 | Standard Windows minimize and taskbar behavior |
| Update downloader | `downloadUpdate` ~1474 | Excluded; releases are manual, no background executable download |

## Protocol migration

Old code uses plain HTTP `api.bgm.tv` password/auth APIs and `marisai.me/onairPlayerApi` third-party Flash parsing. Those endpoints were **not exercised**. The new client uses `https://api.bgm.tv` and the [official current API schemas](https://github.com/bangumi/api/tree/master/open-api):

- `GET /calendar`
- `POST /v0/search/subjects`
- `GET /v0/subjects/{id}`, `GET /v0/episodes`
- `GET /v0/me`, `GET /v0/users/{username}/collections`
- `POST /v0/users/-/collections/{id}`
- `GET/PATCH /v0/users/-/collections/{id}/episodes`

Only protected account routes carry the bearer token. All credentials are omitted from public metadata requests and logs. Redirect following is disabled to prevent bearer forwarding. Public requests were tested against the actual service; authenticated reads/writes were tested with an injected fake HTTP handler, not a real account.

## Limits of recovery

Static inspection recovers intended behavior, not evidence that the 2012 app's services still operate. The old app was not run for pixel-by-pixel comparison. No claim is made that every old view or animation is reproduced. The modern app preserves the central watch-tracking workflow, replaces obsolete dependencies, and explicitly lists omitted features in the README.
