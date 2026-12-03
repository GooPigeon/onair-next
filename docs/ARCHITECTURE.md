# Architecture

`OnAirNext.Core` is a dependency-free .NET library: API DTOs, status mappings, HTTPS API client, atomic JSON persistence, merge policy, pending episode updates and input guards. It accepts an `HttpMessageHandler` so tests can exercise exact routes and payloads without accessing an account.

`OnAirNext.App` is a native WPF executable. The application enables Microsoft's Fluent theme at the application level. Small spacing styles inherit the native styles in a separate resource dictionary; they do not replace control templates. Standard OS chrome provides caption buttons and window management. UI code uses async operations, cancellation and bounded HTTP response buffers/timeouts. Windows DPAPI is invoked directly for the optional token. MediaElement supplies local playback.

`OnAirNext.Tests` is a console test runner with a nonzero exit code on any failure. It uses no third-party test packages. The desktop executable also has an isolated `--smoke-test` path that creates and exercises real WPF windows, writes screenshots and validates the Windows media engine. It uses no real user profile or service credential.

## Synchronization

Editing is local first. A library entry stores collection metadata, cached episode metadata, known episode state and a set of pending episode IDs. Cloud pulls skip locally dirty subjects. Upload is explicit and confirms the account obtained from `/v0/me`. The subject metadata is sent first; pending episode groups are sent in batches of at most 100. Each completed batch is checkpointed locally. A failed request leaves remaining pending IDs intact. Requests are idempotent state updates; retrying a previously sent batch is safe.

This is an explicit local-wins upload policy, not bidirectional conflict resolution. The app does not detect remote modifications made after a pull. It does not mirror remote deletions. Users can inspect their account and local changes before sending them.

## Storage

One application instance per Windows session protects the local profile from concurrent writers. Library writes use a flushed temporary file followed by atomic replacement with a backup. Inputs are validated before import/save. Imported records are merged by timestamp and staged locally for explicit upload. Token storage is separate from exportable data. The application never executes input scripts, Flash content or downloaded updates.
