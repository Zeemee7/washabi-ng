# Setup

## Prerequisites

- .NET 10 SDK (server, shared libraries, tests, plugin build)
- Node.js 24 and npm (web frontend)
- Docker (optional, for container builds/deployment)
- Playnite on Windows with the [DuplicateHider](https://github.com/felixkmh/DuplicateHider) extension (for syncing)
- WSL/Linux shell with `curl`, `git`, and either `unzip` or `python3` (release/install scripts)

## Environment variables (server)

| Variable | Required | Description |
| --- | --- | --- |
| `WASHABI_API_KEY` | yes | Bearer key required by all `/api/sync/*` endpoints; server refuses to start without it |
| `WASHABI_DATA_DIR` | no | Data directory for SQLite DB and covers (default `./data`, `/data` in Docker) |
| `WASHABI_VERSION` | no | Version shown in the UI and `/api/info` (defaults to assembly informational version or `dev`) |
| `ASPNETCORE_URLS` | no | Listening URL, e.g. `http://127.0.0.1:5080` |

## Local development

```bash
# Build the frontend into src/Washabi.Server/wwwroot
cd src/Washabi.Web
npm ci
npm run build

# Run the server (serves API + built frontend)
cd ../..
export WASHABI_API_KEY=dev-secret
export WASHABI_DATA_DIR=./data
export WASHABI_VERSION=dev
dotnet run --project src/Washabi.Server/Washabi.Server.csproj --urls http://127.0.0.1:5080
```

For frontend hot reload, run `npm run dev` in `src/Washabi.Web`; Vite proxies `/api` and `/health` to `http://127.0.0.1:5080`.

## Tests

```bash
# Server/shared tests (search, filters, sync protocol, validation, 5000-game query)
dotnet test src/Washabi.Server.Tests/Washabi.Server.Tests.csproj

# Plugin core tests (fingerprinting, incremental/resumable sync, grouping, HTTP client)
dotnet test src/Washabi.Plugin.Core.Tests/Washabi.Plugin.Core.Tests.csproj

# Web unit tests, typecheck, build and Playwright E2E
cd src/Washabi.Web
npm ci
npm test
npm run build
npx playwright install chromium
npx playwright test
```

The E2E suite starts the server through `scripts/run-e2e-server.sh` on port 5199 with a temporary data directory and the key `e2e-api-key`. On Linux environments missing browser libraries, install Playwright's system dependencies (`npx playwright install-deps chromium`) or provide the libraries via `LD_LIBRARY_PATH`.

## Docker

```bash
docker build -t washabi:local --build-arg VERSION=dev .
docker run --rm -p 8080:8080 \
  -e WASHABI_API_KEY=change-me \
  -v washabi-data:/data \
  washabi:local
```

Open `http://localhost:8080`. The release workflow publishes images as `ghcr.io/zeemee7/washabi-ng:<release-version>` (lowercased repository name, tagged with the release version). TLS and the `games.simon-erhardt.de` subdomain routing are handled by the simon-erhardt.de deployment outside this repository.

## Playnite plugin

### Build and package locally

```bash
./scripts/package-plugin.sh 20261218.230055.0.0
# creates artifacts/washabi-playnite-plugin.pext
```

The script builds `WashabiSync.dll` with `FileVersion`/`InformationalVersion` and `extension.yaml` stamped to the given version.

### Install the latest release locally (WSL)

```bash
./scripts/install-plugin.sh
```

It downloads the `washabi-playnite-plugin.pext` asset from the latest GitHub release, extracts it, and replaces all files in `/mnt/c/Users/simon/AppData/Roaming/Playnite/Extensions/washabi-playnite-plugin`. Override with `WASHABI_PLAYNITE_EXTENSION_DIR`, `WASHABI_REPOSITORY` or `WASHABI_RELEASE_ARTIFACT_URL` if needed.

### Configure in Playnite

Open Playnite's extension/plugin settings for **Washabi Sync** (via Extensions → plugin settings or the Extensions window) and enter:

- **Server URL**: e.g. `https://games.simon-erhardt.de` or `http://localhost:8080`
- **API key**: the server's `WASHABI_API_KEY`

Use **Test connection** to verify authentication and sync protocol compatibility inline. Synchronization runs automatically at startup and after Playnite finishes updating its libraries. DuplicateHider must be installed and enabled; missing configuration, DuplicateHider, authentication or protocol incompatibility is reported under Playnite's bell icon (no popups).

## Releases

```bash
./scripts/release.sh
```

Run on a clean `main` checkout. It computes the UTC version `YYYYMMDD.HHMMSS.0.0`, creates a tag on `main`, and pushes `main` plus the tag. The tag triggers `.github/workflows/release.yml`, which:

1. validates the tag format,
2. builds and pushes the Docker image to GHCR tagged with the release version,
3. builds and attaches `washabi-playnite-plugin.pext` to a new GitHub release.

## Dependency updates

`.github/dependabot.yml` checks npm, NuGet, Docker and GitHub Actions dependencies daily with a 4-day cool-down (`cooldown.default-days: 4`) before version-update PRs are opened. Package versions are pinned in `.csproj` files and `package-lock.json`.
