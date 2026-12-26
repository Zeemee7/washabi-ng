# 0011 — Community score, overview completion status and sync protocol version 2

## Context

The requirements added a community score to a game's metadata and to the overview, filters and sorting. The overview must now also show the completion status. Playnite exposes the community score as `Game.CommunityScore` (an optional 0–100 value, like `CriticScore`). Because the canonical metadata fingerprint excludes nothing, including the new field changes every hash; an old plugin talking to a new server (or vice versa) would otherwise re-upload the entire library on every sync instead of being rejected as incompatible. Existing server databases also predate the new column.

## Options

### Protocol compatibility when the metadata fingerprint changes

- **Keep protocol version 1**: no client changes, but old and new plugin/server pairs silently disagree on hashes and perform a full re-upload on every sync; there is no clear compatibility warning.
- **Bump the sync protocol version to 2**: the existing protocol/version handshake returns HTTP 426 and a bell notification, prompting the user to update the plugin or server. Cost: every plugin and server must be updated together, which is expected for a single-user deployment.

### Database migration for the new column

- **Recreate the database**: simple schema, but loses the stored library and covers until the next sync and breaks the deployment's persistent volume expectation.
- **Add a nullable `community_score INTEGER NULL` column in place on startup**: preserves all stored games and covers; existing rows read as `null` and are re-uploaded incrementally by the plugin because their fingerprint changes. A `null` score remains legitimate when Playnite has no community score.

### API and UI representation

- **Reuse the existing critic score parameter (`scoreFrom`/`scoreTo`)**: no new names, but conflates two independent scores and makes filtering by both impossible to express clearly.
- **Add explicit community score fields**: `communityScore` in metadata, `communityScoreFrom`/`communityScoreTo` query parameters, `communityScoreMin`/`communityScoreMax` facets, `communityScore` sort key, and a separate filter range. Critic score keeps its existing `scoreFrom`/`scoreTo` names. In the UI, the card overlay gains a distinct pink community-score badge and a completion-status pill alongside the cyan critic-score badge, preserving the thumbnail aspect ratio; the detail dialog and filter panel show the new value.

## Decision

- Store `CommunityScore` as a nullable integer (validated 0–100) in the shared DTOs, normalized metadata, canonical fingerprint, SQLite `games.community_score` column (added in place via startup migration), sync payloads, example library and Playnite plugin snapshot.
- Extend the overview and detail API responses with `communityScore`, and extend the overview with `completionStatus`.
- Add community score filtering (`communityScoreFrom`/`communityScoreTo`), facets and sorting (`sort=communityScore`), and render community score plus completion status on the game card and in the detail dialog.
- Bump `WashabiProtocol.Version` from 1 to 2 so incompatible plugin/server combinations are detected automatically.
