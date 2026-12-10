#!/usr/bin/env bash
# Deploys (or updates) the stack from registry images and waits until every replica is running and healthy.
# Settings: swarm.env or the shell (STACK_NAME, TANDEM_VERSION, WEB_PORT, PUBLIC_URL).
#   TANDEM_VERSION=1.1.0 scripts/deploy.sh   # rolling update
set -euo pipefail
. "$(dirname "$0")/lib.sh"
require docker
load_env

info "Deploying stack $STACK_NAME (version $TANDEM_VERSION, port $WEB_PORT)"
# --with-registry-auth: nodes can pull private GHCR images with this client's login.
# --prune: services no longer in stack.yml are removed.
docker stack deploy --with-registry-auth --prune --detach=true -c "$ROOT/stack.yml" "$STACK_NAME"

for service in db api web; do
  info "Waiting for ${STACK_NAME}_$service"
  wait_converged "${STACK_NAME}_$service" 300 || {
    docker service ps --no-trunc "${STACK_NAME}_$service" | head -10
    die "${STACK_NAME}_$service is not healthy"
  }
done

docker stack services "$STACK_NAME"
info "Local URL:  http://localhost:$WEB_PORT"
info "Public URL: $PUBLIC_URL (Cloudflare tunnel -> http://localhost:$WEB_PORT)"
