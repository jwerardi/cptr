#!/usr/bin/env bash
# Check by default. Only --push creates and sends a release tag.
set -euo pipefail
cd "$(dirname "$0")/.."
version="$(tr -d '\r\n' < VERSION)"
[[ "$version" =~ ^[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}$ ]] || { echo 'Invalid VERSION' >&2; exit 1; }
tag="v$version"
[[ -z "$(git status --porcelain)" ]] || { echo 'Commit your changes first.' >&2; exit 1; }
if git rev-parse -q --verify "refs/tags/$tag" >/dev/null; then
  echo "$tag already exists. Choose a new VERSION." >&2
  exit 1
fi
case "${1:-}" in
  '') echo "Ready for $tag at $(git rev-parse --short HEAD). Run bash scripts/release.sh --push to tag this commit." ;;
  --push)
    head="$(git rev-parse HEAD)"
    main="$(git ls-remote --exit-code origin refs/heads/main | cut -f1)"
    [[ "$head" == "$main" ]] || { echo 'Push this commit to origin/main first.' >&2; exit 1; }
    git tag "$tag" "$head"
    git push origin "refs/tags/$tag"
    ;;
  *) echo 'Usage: bash scripts/release.sh [--push]' >&2; exit 1 ;;
esac
