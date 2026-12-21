#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

if [[ "$(git branch --show-current)" != "main" ]]; then
  echo "Releases must be created from the main branch." >&2
  exit 1
fi

if [[ -n "$(git status --porcelain)" ]]; then
  echo "Working tree is not clean. Commit or stash your changes first." >&2
  exit 1
fi

VERSION="$(date -u +%Y%m%d.%H%M%S.0.0)"
if ! [[ "$VERSION" =~ ^[0-9]{8}\.[0-9]{6}\.0\.0$ ]]; then
  echo "Computed an invalid release version: $VERSION" >&2
  exit 1
fi

if git rev-parse -q --verify "refs/tags/$VERSION" >/dev/null; then
  echo "Tag $VERSION already exists." >&2
  exit 1
fi

git tag "$VERSION"
if ! git push --atomic origin main "refs/tags/$VERSION"; then
  git tag -d "$VERSION" >/dev/null
  exit 1
fi
echo "Released Washabi $VERSION"
