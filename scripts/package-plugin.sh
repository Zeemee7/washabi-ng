#!/usr/bin/env bash
set -euo pipefail

VERSION="${1:-}"
if [[ -z "$VERSION" ]]; then
  echo "Usage: $0 <version> (e.g. 20261218.230055.0.0)" >&2
  exit 1
fi

if [[ ! "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  echo "Version must consist of four numeric parts: $VERSION" >&2
  exit 1
fi

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

dotnet build src/Washabi.Plugin/Washabi.Plugin.csproj -c Release -p:Version="$VERSION" -v minimal

OUTPUT_DIR="src/Washabi.Plugin/bin/Release/net462"
STAGING="$(mktemp -d)"
cleanup() {
  rm -rf "$STAGING"
}
trap cleanup EXIT

for file in WashabiSync.dll Washabi.Plugin.Core.dll Washabi.Shared.dll icon.png; do
  if [[ ! -f "$OUTPUT_DIR/$file" ]]; then
    echo "Expected plugin build output is missing: $OUTPUT_DIR/$file" >&2
    exit 1
  fi
  cp "$OUTPUT_DIR/$file" "$STAGING/$file"
done

sed -E "s/^Version:.*/Version: ${VERSION}/" src/Washabi.Plugin/extension.yaml > "$STAGING/extension.yaml"
grep -q "^Version: ${VERSION}$" "$STAGING/extension.yaml"

mkdir -p artifacts
OUTPUT="artifacts/washabi-playnite-plugin.pext"
python3 - "$STAGING" "$OUTPUT" <<'PY'
import os
import sys
import zipfile

staging, output = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(output, "w", zipfile.ZIP_DEFLATED) as archive:
    for name in sorted(os.listdir(staging)):
        path = os.path.join(staging, name)
        if os.path.isfile(path):
            archive.write(path, arcname=name)
PY

echo "Created $OUTPUT (version $VERSION)"
