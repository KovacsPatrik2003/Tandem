#!/usr/bin/env bash
# Fallback for CI: builds both images for amd64 + arm64 and pushes them to GHCR.
#   docker login ghcr.io -u <user>     # token with write:packages
#   scripts/build-push.sh 1.0.0
set -euo pipefail
. "$(dirname "$0")/lib.sh"
require docker

version="${1:-}"
[ -n "$version" ] || die "usage: $0 <version>   (e.g. 1.0.0; never latest)"
[ "$version" != "latest" ] || die "latest is not used: give an explicit version"
registry="${IMAGE_PREFIX:-ghcr.io/kovacspatrik2003}"
platforms="${PLATFORMS:-linux/amd64,linux/arm64}"

for image in api:backend web:frontend; do
  name="tandem-${image%%:*}"
  context="$ROOT/${image#*:}"
  info "Building $registry/$name:$version for $platforms"
  docker buildx build --platform "$platforms" --target runtime \
    --build-arg "APP_VERSION=$version" \
    -t "$registry/$name:$version" --push "$context"
done
