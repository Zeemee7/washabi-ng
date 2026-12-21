#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DATA_DIR="$(mktemp -d "${TMPDIR:-/tmp}/washabi-e2e.XXXXXX")"

cleanup() {
  rm -rf "$DATA_DIR"
}
trap cleanup EXIT

if [[ ! -f "$ROOT/src/Washabi.Server/wwwroot/index.html" ]]; then
  echo "The frontend must be built first: cd src/Washabi.Web && npm run build" >&2
  exit 1
fi

export WASHABI_API_KEY="e2e-api-key"
export WASHABI_DATA_DIR="$DATA_DIR"
export WASHABI_VERSION="20261218.230055.0.0"
export ASPNETCORE_URLS="http://127.0.0.1:5199"
export ASPNETCORE_ENVIRONMENT="Development"

exec dotnet run --project "$ROOT/src/Washabi.Server/Washabi.Server.csproj" --no-launch-profile -c Release
