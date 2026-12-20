#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
bash macOS/build.sh
app="$(cat macOS/build/latest.txt)"
mkdir -p dist/macos
archive="cptr-macOS.zip"
ditto -c -k --keepParent "$app" "$(dirname "$app")/$archive"
mv -f "$(dirname "$app")/$archive" "dist/macos/$archive"
cd dist/macos
unzip -tq "$archive"
shasum -a 256 "$archive" > "$archive.sha256"
shasum -a 256 -c "$archive.sha256"
