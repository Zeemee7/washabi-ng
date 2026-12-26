# 0004 — Playnite synchronization protocol and authentication

## Context

Playnite must synchronize incrementally and automatically over HTTP, regardless of where the server runs. Transfers must be fast (changed games detected without hashing image bytes), resumable after cancellation, and able to delete games that disappeared from Playnite only after a successful run. Sync endpoints are exposed on the public server, while library viewing is public; the write path therefore needs authentication.

## Options

### REST manifest + per-game upsert + explicit complete

1. `GET /api/sync/manifest` returns `{ id, hash }` for every stored game. The hash is SHA-256 over canonicalized metadata plus a lightweight thumbnail version string (path/URL + size + timestamp), not image bytes.
2. The plugin computes the same hash locally and uploads only games that are missing, have a different hash, or have a missing hash on the server (e.g. a missing cover file or incomplete metadata).
3. `PUT /api/sync/games/{id}` validates and commits one game and its thumbnail immediately.
4. `POST /api/sync/complete` sends ids that are no longer in the Playnite library, and deletes them.

- Pros: each uploaded game is durable immediately, so cancellation or network failure resumes without resending; deletions happen only at the end; thumbnails travel in the same request; a protocol version header lets both sides detect incompatibility; simple HTTP that works with any reverse proxy.
- Cons: one HTTP request per changed game (acceptable because sync is incremental); manifest is proportional to library size (still well under 1 MB for 5000 games).

### Batch upload with a single transaction

- Pros: fewer requests.
- Cons: cancelling mid-batch risks resending already transferred games; large request bodies; harder to resume cleanly.

### WebSocket / custom TCP protocol

- Pros: push updates.
- Cons: unnecessary complexity; harder to deploy behind reverse proxies; not needed for startup/update-triggered sync.

## Decision

Use the REST manifest/upsert/complete protocol and store the canonical metadata hash in `Washabi.Shared.GameFingerprint` so plugin and server agree byte-for-byte.

- Every sync request requires `Authorization: Bearer <WASHABI_API_KEY>` and `X-Washabi-Protocol-Version: 1`. Missing or wrong credentials return 401; unsupported protocol versions return 426 with server version details. The plugin checks the manifest response protocol version as well.
- The API key is compared in constant time (SHA-256 + fixed-time equality). It is configured on the server via `WASHABI_API_KEY` and in the plugin settings.
- Validation rejects non-GUID ids, missing title/description/date, out-of-range years/scores, non-http(s) link URLs, unsupported thumbnail content types/sizes, and thumbnails whose magic bytes do not match the declared type. Request bodies are capped at 36 MB and thumbnails at 20 MB. The plugin additionally downsizes covers larger than 4 MB to at most 600×900 JPEG before upload.
- Public read endpoints (`/api/games`, `/api/facets`, `/api/info`, `/health`) remain unauthenticated per requirements.

Addendum: the protocol version was bumped to 2 when `communityScore` joined the metadata fingerprint (see [0011](0011-community-score-and-overview-fields.md)). The header value is always `WashabiProtocol.Version`.
