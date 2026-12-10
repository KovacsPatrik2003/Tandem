#!/usr/bin/env bash
# Removes the stack and waits until its networks are gone (an immediate redeploy would fail otherwise).
#   scripts/teardown.sh            # data volume is kept
#   scripts/teardown.sh --volumes  # also deletes the database volume, after confirmation (--yes skips it)
set -euo pipefail
. "$(dirname "$0")/lib.sh"
require docker
load_env

delete_volume=0
confirmed=0
for arg in "$@"; do
  case "$arg" in
    --volumes) delete_volume=1 ;;
    --yes) confirmed=1 ;;
    *) die "unknown option: $arg" ;;
  esac
done

info "Removing stack $STACK_NAME"
docker stack rm "$STACK_NAME" || true

info "Waiting for the stack's containers and networks to disappear"
for _ in $(seq 1 60); do
  containers="$(docker ps -aq --filter "label=com.docker.stack.namespace=$STACK_NAME")"
  networks="$(docker network ls -q --filter "label=com.docker.stack.namespace=$STACK_NAME")"
  [ -z "$containers$networks" ] && break
  sleep 2
done
[ -z "$containers$networks" ] || die "stack resources still present; try again in a few seconds"

if [ "$delete_volume" = 1 ]; then
  volume="${STACK_NAME}_db-data"
  if [ "$confirmed" != 1 ]; then
    printf 'Delete volume %s and ALL its data? Type "yes": ' "$volume"
    read -r answer
    [ "$answer" = "yes" ] || die "volume kept"
  fi
  docker volume rm "$volume"
  info "Deleted volume $volume"
fi
info "Done"
