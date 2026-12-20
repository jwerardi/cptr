#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if ! command -v cygpath >/dev/null; then
  echo 'Run the Windows build in Git Bash on Windows x64.' >&2
  exit 1
fi
MSYS2_ARG_CONV_EXCL='*' powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -aw Source/Build.ps1)"
(cd dist/windows && sha256sum -c cptr.exe.sha256)
