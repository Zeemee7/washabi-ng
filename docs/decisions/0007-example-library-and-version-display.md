# 0007 — Example library and visible release version

## Context

When the real library is empty, Washabi must show exactly three example games (Doom, Dune 2, Goblins 3), clearly marked as examples, and hide them as soon as any real game exists. The release version must be shown subtly and remain visible without scrolling.

## Options

### Seed examples into the database

- Pros: one code path.
- Cons: they would appear in the sync manifest and could be deleted or conflict with real synced games; requires cleanup logic.

### Serve examples from the server when the database has zero games

- Pros: no pollution of stored data or sync manifest; examples still support search/filter/sort/detail through the same API; automatically disappear as soon as the first real game is stored and reappear if all real games are removed.
- Cons: example metadata and SVG covers are code/resources in the server.

### Hard-code examples only in the frontend

- Pros: no server data.
- Cons: duplicate query/filter/detail models; detail view and API differ for examples.

## Decision

Keep example games in `ExampleLibrary` on the server with embedded SVG covers. `GET /api/games`, `/api/facets`, `/api/games/{id}` and `/api/games/{id}/thumbnail` serve examples only while the database has zero games, with `isExample: true` and `isExampleLibrary: true`. The frontend adds an "Example" badge to cards/details and a banner explaining that they are replaced by the Playnite library.

The release version comes from `WASHABI_VERSION` (set by the Docker build/release) or assembly informational version, exposed at `/api/info` and `/health`. The frontend displays it as `v<version>` in the sticky header, so it is always visible without scrolling on desktop and mobile.
