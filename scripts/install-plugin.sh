#!/usr/bin/env bash
set -euo pipefail

REPOSITORY="${WASHABI_REPOSITORY:-Zeemee7/washabi-ng}"
EXTENSION_DIR="${WASHABI_PLAYNITE_EXTENSION_DIR:-/mnt/c/Users/simon/AppData/Roaming/Playnite/Extensions/washabi-playnite-plugin}"
DOWNLOAD_URL="${WASHABI_RELEASE_ARTIFACT_URL:-https://github.com/${REPOSITORY}/releases/latest/download/washabi-playnite-plugin.pext}"

TMP_DIR="$(mktemp -d)"
cleanup() {
  rm -rf "$TMP_DIR"
}
trap cleanup EXIT

ARCHIVE="$TMP_DIR/washabi-playnite-plugin.pext"
EXTRACTED="$TMP_DIR/extracted"
mkdir -p "$EXTRACTED"

echo "Fetching latest Washabi Sync extension from $DOWNLOAD_URL"
curl -fsSL "$DOWNLOAD_URL" -o "$ARCHIVE"

if command -v unzip >/dev/null 2>&1; then
  unzip -q -o "$ARCHIVE" -d "$EXTRACTED"
else
  python3 -c 'import sys, zipfile; zipfile.ZipFile(sys.argv[1]).extractall(sys.argv[2])' "$ARCHIVE" "$EXTRACTED"
fi

if [[ ! -f "$EXTRACTED/extension.yaml" ]]; then
  echo "The downloaded extension archive does not contain extension.yaml." >&2
  exit 1
fi

echo "Replacing all files in $EXTENSION_DIR"
rm -rf "$EXTENSION_DIR"
mkdir -p "$EXTENSION_DIR"
cp -a "$EXTRACTED/." "$EXTENSION_DIR/"

echo "Installed Washabi Sync to $EXTENSION_DIR"
