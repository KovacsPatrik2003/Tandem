#!/usr/bin/env bash
# Deploys (or updates) the stack from registry images and waits until every replica is running and healthy.
# Settings: swarm.env or the shell (STACK_NAME, TANDEM_VERSION, WEB_PORT, PUBLIC_URL).
#   TANDEM_VERSION=1.1.0 scripts/deploy.sh   # rolling update
set -euo pipefail
. "$(dirname "$0")/lib.sh"
require docker curl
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

# Healthy replicas are not enough: nginx finds the API replicas only on its next DNS lookup of tasks.api, and
# until then POST requests get 502. A POST (no VIP fallback) answered by the API proves the whole path works.
info "Waiting for the API through the web entry point"
for _ in $(seq 1 60); do
  if curl -s -o /dev/null -D - --max-time 3 -X POST "http://127.0.0.1:$WEB_PORT/api/projects" | grep -qi '^x-served-by:'; then
    ready=1
    break
  fi
  sleep 1
done
[ "${ready:-0}" = 1 ] || die "http://127.0.0.1:$WEB_PORT does not reach the API"

docker stack services "$STACK_NAME"
info "Local URL:  http://127.0.0.1:$WEB_PORT"
info "Public URL: $PUBLIC_URL (Cloudflare tunnel -> port $WEB_PORT)"
