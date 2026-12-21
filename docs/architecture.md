# Architecture

## Overview

Washabi is a single-user game library viewer with three cooperating parts:

1. **Washabi Web** (`src/Washabi.Web`): a React + TypeScript single-page app showing the searchable, filterable, sortable game grid and detail dialog.
2. **Washabi Server** (`src/Washabi.Server`): an ASP.NET Core 10 minimal API that serves the built web app, exposes public read endpoints, stores games in SQLite with cover files on disk, and provides an authenticated incremental sync API.
3. **Washabi Sync** (`src/Washabi.Plugin`, `src/Washabi.Plugin.Core`, `src/Washabi.Shared`): a Playnite generic plugin that snapshots the user's Playnite library (using DuplicateHider groups), computes metadata fingerprints, and synchronizes changed/new/removed games to the server over HTTP.

Shared code in `src/Washabi.Shared` (DTOs, canonical fingerprinting, title search normalization, protocol constants) is compiled for both the server and plugin so both sides agree exactly on hashes and search behavior.

## Systems and components

```
┌──────────────────────────┐        HTTP (public, no auth)        ┌────────────────────────────────┐
│ Browser                  │ ───────────────────────────────────▶ │ Washabi Server (ASP.NET Core)  │
│ React SPA (Washabi Web)  │ ◀─────────────────────────────────── │  /api/games, /api/facets,      │
│  grid, search, filters,  │        JSON + thumbnail files        │  /api/games/{id}, /api/info   │
│  sort, detail <dialog>   │                                      │                                │
└──────────────────────────┘                                      │  LibraryQueryService           │
                                                                  │  GameStore (SQLite + covers)   │
┌──────────────────────────┐   HTTP (Bearer API key + protocol)   │  ExampleLibrary (embedded SVG) │
│ Playnite (Windows)       │ ───────────────────────────────────▶ │  /api/sync/* (auth)            │
│  Washabi Sync plugin     │  manifest → PUT changed → complete  │                                │
│  DuplicateHider extension│                                      │  static frontend (wwwroot)     │
│  Playnite database/covers│                                      └───────────────┬────────────────┘
└──────────────────────────┘                                                      │
                                                                         SQLite DB + covers volume
                                                                                  (/data)
```

### Washabi Server

- **Endpoints**: public `GET /api/info`, `/health`, `/api/games` (query/filter/sort/pagination), `/api/facets`, `/api/games/{id}`, `/api/games/{id}/thumbnail`; authenticated `GET /api/sync/compatibility`, `GET /api/sync/manifest`, `PUT /api/sync/games/{id}`, `POST /api/sync/complete`.
- **GameStore**: SQLite tables `games`, `game_sources`, `game_categories`, `game_store_links`; covers stored as `<data>/covers/<id>.bin`; WAL mode. Each game upsert commits in a transaction so cancelled syncs keep already transferred games. Complete deletes only games named in `removedIds`.
- **LibraryQueryService**: loads library metadata (typically small for the single user, 5000 games fits comfortably in memory), applies search/filters/sorting and returns one page with facets computed from the full library. Example games are used in place of the library only when there are zero stored games.
- **Security**: API key from `WASHABI_API_KEY` enforced with fixed-time comparison on sync routes; protocol header check returns 426 on mismatch; payload validation and size limits; cover bytes validated by magic number; security response headers including CSP; HTML descriptions are additionally sanitized by DOMPurify in the browser before rendering. Read endpoints are public as required.

### Washabi Sync plugin

- **Shell** (`Washabi.Plugin`, net462 WPF): `WashabiSyncPlugin` hooks `OnApplicationStarted`, `OnLibraryUpdated`, `OnApplicationStopped`; schedules sync after startup delay and on library updates, waiting while Playnite's `GameAdditionAllowed` is false. Reads Playnite games, categories, completion statuses, links, covers and DuplicateHider groups on the UI thread to build an immutable snapshot.
- **Core** (`Washabi.Plugin.Core`, netstandard2.0/net462): `LibraryResolver` selects one representative per DuplicateHider group and merges source libraries; `WashabiSyncEngine` computes `GameFingerprint` hashes, diffs against the manifest, uploads changed/missing games with thumbnails, reports progress as `Synced x/y games to Washabi`, and calls complete with removed ids. `HttpWashabiSyncApi` handles JSON over HTTP, auth/protocol headers and maps 401/426 to typed errors.
- **Plugin UI**: standard Playnite plugin settings view (server URL, API key, inline connection test), bell notifications for configuration/auth/compatibility/network errors, logs via Playnite's `LogManager`, status bar progress through reflection on Playnite's main view model (the SDK has no public setter).

### Actors and external systems

- **Single user / viewer**: opens `games.simon-erhardt.de` in a browser (or runs the server locally) without authentication.
- **Playnite user**: installs Washabi Sync (and DuplicateHider) in Playnite; plugin runs automatically when Playnite starts or finishes updating its library.
- **GitHub / GHCR**: hosts the repository, release workflow artifacts (`.pext`), and versioned server Docker images.
- **simon-erhardt.de hosting**: terminates TLS and proxies the subdomain to the Washabi container; integration/deployment is outside this repository.

## Synchronization flow

1. Plugin schedules sync; checks settings and DuplicateHider availability; builds groups on UI thread.
2. `GET /api/sync/manifest` returns stored game ids and canonical hashes (null if server metadata/cover is incomplete).
3. Plugin computes local hashes from metadata + lightweight thumbnail version; uploads new/changed/incomplete games via `PUT /api/sync/games/{id}` (metadata + base64 thumbnail), updating the status bar after each.
4. After all uploads succeed, `POST /api/sync/complete` sends ids no longer present locally (removed or hidden in Playnite). If cancelled earlier, no deletions happen and uploaded games remain, so the next run resumes incrementally.
5. New/removed games and examples are reflected on the next browser request.

## Technology and deployment

- .NET 10 (server), .NET Framework 4.6.2 (Playnite plugin target), .NET Standard 2.0 shared library, SQLite via `Microsoft.Data.Sqlite`.
- React 19, TypeScript, Vite, DOMPurify; tested with Vitest, Playwright and xUnit.
- Multi-stage `Dockerfile` builds the frontend, publishes the server, and runs it as non-root on port 8080 with `/data` volume and `WASHABI_VERSION` baked from the release tag.
- GitHub Actions: CI runs all tests and Docker build; tag pushes matching `YYYYMMDD.HHMMSS.0.0` build/push the GHCR image, package/stamp the Playnite `.pext`, and create a GitHub release with the artifact.
- A root `release.sh` script creates the UTC date/time version, tags the latest `main` commit and pushes both.
