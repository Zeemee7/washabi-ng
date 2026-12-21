# 0001 — Server stack and storage

## Context

Washabi needs an HTTP server that serves the web UI, stores up to 5000 games with their metadata and thumbnails, exposes a public read API, and offers an authenticated incremental synchronization API for the Playnite plugin. It must be deployable as a Docker image and should share contracts and validation logic with the C# Playnite plugin.

## Options

### ASP.NET Core 10 minimal API + SQLite + filesystem covers

- Pros: same ecosystem as the Playnite plugin, so DTOs, fingerprinting and search normalization can live in a shared C# library; excellent performance; built-in static file hosting, configuration, logging and security primitives; single-file SQLite database plus cover files is simple to back up and mount as a Docker volume; no external database required.
- Cons: .NET runtime image is larger than some alternatives; WAL SQLite writes are single-writer (fine for one user).

### Node.js/Express + SQLite

- Pros: small runtime, natural fit with the React frontend.
- Cons: duplicates contracts/search/fingerprint logic across C# and TypeScript; risk of drift between plugin and server; Playnite plugin is C# anyway.

### Go + SQLite

- Pros: small static binary, fast.
- Cons: duplicate C#/Go domain logic; more custom plumbing for static hosting and validation.

### PostgreSQL

- Pros: stronger concurrent write capabilities.
- Cons: unnecessary operational overhead for one user and 5000 games.

## Decision

Use ASP.NET Core 10 minimal APIs and `Microsoft.Data.Sqlite` with a single SQLite database in the data directory. Thumbnails are stored as files in `<data>/covers` and served by the server; metadata stays in SQLite. Shared contracts, canonical metadata fingerprints and search normalization live in `src/Washabi.Shared`.

The server reads configuration from environment variables (`WASHABI_API_KEY`, `WASHABI_DATA_DIR`, `WASHABI_VERSION`) and fails fast when the API key is missing. Public read endpoints need no authentication; all sync endpoints require a bearer API key and a compatible protocol version header. The container runs as the non-root `app` user and exposes port 8080.
