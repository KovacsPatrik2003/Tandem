#!/usr/bin/env bash
# Turns this Docker Engine into a single-node swarm manager (idempotent) and marks it as the database node.
# Optional: ADVERTISE_ADDR=<ip> when the host has several addresses.
set -euo pipefail
. "$(dirname "$0")/lib.sh"
require docker

if [ "$(docker info --format '{{.Swarm.LocalNodeState}}')" = "active" ]; then
  info "Swarm already active"
else
  info "Initializing swarm"
  if [ -n "${ADVERTISE_ADDR:-}" ]; then
    docker swarm init --advertise-addr "$ADVERTISE_ADDR"
  else
    docker swarm init
  fi
fi

[ "$(docker info --format '{{.Swarm.ControlAvailable}}')" = "true" ] || die "this node is not a swarm manager"

# The database volume lives on this node; the stack's placement constraint keeps PostgreSQL here.
node_id="$(docker info --format '{{.Swarm.NodeID}}')"
docker node update --label-add tandemswarm.db=true "$node_id" >/dev/null
info "Labelled node $(docker node inspect --format '{{.Description.Hostname}}' "$node_id") with tandemswarm.db=true"

docker node ls
