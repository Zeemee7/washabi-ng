# 0009 — Dependency updates with a four-day cool-down

## Context

All project dependencies (Docker base images, npm packages, NuGet packages, GitHub Actions) must be kept up to date with a cool-down phase of 4 days, so freshly published releases are not picked up immediately.

## Options

### Dependabot with `cooldown.default-days: 4`

- Pros: native GitHub integration, no external app; supports npm, NuGet, Docker and GitHub Actions ecosystems; respects the cooldown before opening version-update PRs; security updates remain possible; configured in `.github/dependabot.yml`.
- Cons: only controls PR creation, so install/build files should pin versions; pinned exact versions and lockfiles ensure builds do not float to newer releases in the meantime.

### Renovate with `minimumReleaseAge: "4 days"`

- Pros: fine-grained scheduling and grouping.
- Cons: needs the Renovate app installed; overlaps with Dependabot; extra configuration for a small repository.

### No automation

- Pros: no config.
- Cons: fails the requirement that dependencies stay up to date.

## Decision

Use `.github/dependabot.yml` for npm (`/src/Washabi.Web`), NuGet (every project directory), Docker (`/`) and GitHub Actions (`/`), all with a daily schedule and `cooldown: default-days: 4`. Exact package versions in `.csproj` files and `package-lock.json` (with `npm ci` in CI/Docker) ensure builds use reviewed versions rather than floating ranges.
