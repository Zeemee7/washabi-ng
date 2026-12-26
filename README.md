# Washabi

Washabi (from South German “Was hab' i” — “what do I have”) is a modern, dark-themed web game library for mature gamers with large collections, synchronized automatically from [Playnite](https://playnite.link) via the **Washabi Sync** plugin.

The library is a browser app showing a neon-accented grid of box-art cards with title, release year, critic score, community score, completion status and source libraries on a semi-transparent overlay, plus search (with stop-word handling and quoted phrases), sorting by title, release year, critic score, community score or date added, filters for release year, source library, critic score, community score, date added, completion status and categories, and a full detail view. It handles up to 5000 games smoothly, shows three clearly marked example games when empty, and displays the release version in the header. Playnite synchronization is incremental and resumable, relies on DuplicateHider to merge duplicate copies into one game with multiple source libraries, and runs automatically after Playnite finishes updating its libraries.

The project logo is a stylized wasabi root (`assets/logo.svg`, also used as the Playnite extension icon).

## Documentation

- [Requirements](requirements.md) — authoritative product requirements
- [Architecture](docs/architecture.md) — systems, components, sync flow and deployment
- [Setup](docs/setup.md) — local development, tests, Docker, plugin installation and releases
- [Decisions](docs/decisions/) — architecture decision records (server stack, frontend, search semantics, sync protocol, DuplicateHider integration, plugin implementation, examples/version, release process, dependency cool-down, filterable fields, community score)
