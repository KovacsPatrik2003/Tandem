#!/usr/bin/env bash
# The live demo's switches in one place.
#   scripts/demo.sh status        stack services + tasks
#   scripts/demo.sh kill-api      SIGKILL one API container (Swarm starts a replacement)
#   scripts/demo.sh stop-api      graceful stop of one API container (SIGTERM, then replacement)
#   scripts/demo.sh kill-web      SIGKILL one web container
#   scripts/demo.sh scale-api <n> / scale-web <n>
#   scripts/demo.sh restart-db    recreate the database container (same volume)
#   scripts/demo.sh watch         live task list (Ctrl+C to quit)
set -euo pipefail
. "$(dirname "$0")/lib.sh"
require docker
load_env

stop_one() { # stop_one <service> <kill|stop>
  local service="${STACK_NAME}_$1" container
  container="$(service_containers "$service" | head -1)"
  [ -n "$container" ] || die "no running container of $service on this node"
  info "docker $2 $(docker inspect --format '{{.Name}}' "$container")"
  docker "$2" "$container" >/dev/null
  docker service ps "$service" | head -6
}

case "${1:-status}" in
  status)
    docker stack services "$STACK_NAME"
    echo
    docker stack ps "$STACK_NAME" --filter desired-state=running
    ;;
  kill-api) stop_one api kill ;;
  stop-api) stop_one api stop ;;
  kill-web) stop_one web kill ;;
  stop-web) stop_one web stop ;;
  scale-api | scale-web)
    [ -n "${2:-}" ] || die "usage: $0 $1 <replicas>"
    docker service scale "${STACK_NAME}_${1#scale-}=$2"
    ;;
  restart-db)
    docker service update --force "${STACK_NAME}_db"
    ;;
  watch)
    while true; do
      clear
      date
      docker stack services "$STACK_NAME"
      echo
      docker stack ps "$STACK_NAME" | head -25
      sleep 2
    done
    ;;
  *) die "unknown command: $1 (see the header of $0)" ;;
esac
