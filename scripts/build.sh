#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
version="$(tr -d '\r\n' < VERSION)"
[[ "$version" =~ ^[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}$ ]] || { echo 'Expected X.Y.Z in VERSION' >&2; exit 1; }
if [[ "${GITHUB_REF_TYPE:-}" == tag && "${GITHUB_REF_NAME:-}" != "v$version" ]]; then
  echo "Tag must match VERSION (v$version)" >&2
  exit 1
fi
case "$(uname -s)" in
  MINGW*|MSYS*|CYGWIN*) exec bash scripts/build-windows.sh ;;
  Darwin) exec bash scripts/build-macos.sh ;;
  *) echo 'Build on Windows x64 (Git Bash) or macOS 15+.' >&2; exit 1 ;;
esac
