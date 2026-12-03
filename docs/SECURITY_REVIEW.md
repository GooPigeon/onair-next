# Pre-publication review — 2026-12-04

## Scope and decision

Reviewed the supplied AIR archive statically and the exact new source publication surface. The original package was not installed or run. New source is a separate implementation; original binary/code/artwork and extracted materials are excluded. No material blocker was identified in the new source publication surface within this review's scope. This is not a legal opinion or malware-free certification.

## Secrets and personal data

The archive contains no saved user database, password file or private key. The signature contains a public signing certificate, not its private key. Static code reveals the old app's password persistence behavior; no actual user's password is present in the package.

The new source and documentation were pattern-scanned for common GitHub/service/AWS tokens, private keys, personal user paths and email-like data. Tracked files were checked for prohibited runtime/original/private artifacts. Only synthetic test values are used. Test profiles, encrypted token samples, original AIR/SWFs, private libraries, build caches and debug symbols are excluded from Git. Graphical captures contain synthetic data. Build logs that expose local machine paths are not published.

The optional app token is stored separately with Windows DPAPI, never exported, and attached only to authenticated requests to `https://api.bgm.tv`. Public metadata requests carry no bearer. No telemetry is implemented. HTTPS redirects are not followed. User links are manually entered and must use HTTPS without embedded credentials.

## Malware / executable behavior

The source archive consists of AIR metadata, two SWFs, icon PNGs and a small HTML Flash wrapper. Static searches of the decompressed strings and decompiled main scripts found no explicit native process execution, shell launcher, command scripts or private-key material. This is a limited indicator review, not exhaustive proof.

Risky legacy behavior found during inspection: HTTP password/auth traffic and persistent password storage; obsolete third-party Flash URL resolution; a downloaded AIR updater. None is included in the new app. The original was never executed.

The new app has no remote code execution/update mechanism, embedded Flash, HTML injection surface, arbitrary command template or media downloading facility. Shell opening is limited to validated HTTPS links. Native calls are limited to Windows DPAPI token protection. Local playback goes through Windows MediaElement.

A read-only/custom Microsoft Defender scan was attempted on the source artifact with remediation disabled. The local engine returned `0x80004005`, exit 2; **an antivirus clean result is not available**. No scanner/security settings were altered. No original binary is being redistributed.

## Licensing and attribution

The AIR descriptor and original about view identify Sai / MariSai.me and Sai / Bangumi. The official introduction also credits kan for background artwork. No usable source redistribution license was found in the artifact. Consequently no original code, extracted artwork, icons, Flash components, certificate/signature material or binary is in this repository or the build.

The newly authored implementation is MIT licensed; it reproduces generic watch-tracking behavior and current API interactions. It is not described as a formal clean-room exercise. Existing author/product names are used only for identification and attribution, with no claim of endorsement. Metadata is fetched at runtime; it is not relicensed or bundled.

Runtime redistribution retains the exact Microsoft runtime-pack licenses and third-party notices under `licenses/` in the portable archive. Operating-system fonts/icons are referenced, not copied. The GPL analysis tool is not linked or distributed. No unlicensed third-party application package is included in the source.

## Remaining limits

No independent legal review, penetration test, complete malware analysis, code signing or real-account write test was performed. If later evidence identifies a conflicting license, copied asset or security defect, publication must be reassessed. Current verified tests and their limits are recorded separately in [TEST_EVIDENCE.md](TEST_EVIDENCE.md).
