#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
[[ -z "$(git status --porcelain)" ]] || { echo 'Commit all source changes before packaging.' >&2; exit 1; }
version="$(git show HEAD:VERSION | tr -d '\r\n')"
[[ "$version" =~ ^[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}$ ]] || exit 1
mkdir -p dist
git archive --format=zip --prefix=cptr/ -o "dist/cptr-$version-source.zip" HEAD
echo "Packaged committed files in dist/cptr-$version-source.zip"
