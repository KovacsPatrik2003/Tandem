#!/usr/bin/env bash
# 04 Persistence: an issue survives recreating the database container on the same node (same named volume).
#   --full  additionally removes and redeploys the whole stack (scripts/teardown.sh + scripts/deploy.sh).
set -uo pipefail
. "$(dirname "$0")/lib.sh"
start_evidence 04-persistence "Test 04 - persistence: data survives recreating the database container"

full=0
[ "${1:-}" = "--full" ] && full=1

db_container() { service_containers "$DB_SERVICE" | head -1; }
db_volume() {
  docker inspect --format '{{range .Mounts}}{{if eq .Destination "/var/lib/postgresql/data"}}{{.Name}}{{end}}{{end}}' "$1"
}

# After the database restarts the API's pooled connections are stale; retry until it answers again.
read_back() {
  for _ in $(seq 1 30); do
    api GET "/projects/$key/issues/$ISSUE_NUMBER"
    if [ "$STATUS" = 200 ]; then break; fi
    if [ "$STATUS" = 401 ]; then login >/dev/null; fi
    sleep 2
  done
  echo "GET /api/projects/$key/issues/$ISSUE_NUMBER -> HTTP $STATUS (served by $SERVED)"
  [ "$STATUS" = 200 ] && [ "$(printf '%s' "$BODY" | jq -r .title)" = "$title" ]
}

check "login succeeds" login
key="$(unique_key)"
title="Persistence test $(openssl rand -hex 6)"
check "project created" create_project "$key"
check "issue created" create_issue "$key" "$title"

step "Database container before"
before="$(db_container)"
volume_before="$(db_volume "$before")"
run docker ps --filter "label=com.docker.swarm.service.name=$DB_SERVICE" --format '{{.ID}} {{.Names}} {{.Status}}'
echo "volume: $volume_before"

step "Recreate the database container"
run docker service update --force --detach=false -q "$DB_SERVICE"
check "database back to 1/1" wait_converged "$DB_SERVICE" 120
after="$(db_container)"
run docker ps --filter "label=com.docker.swarm.service.name=$DB_SERVICE" --format '{{.ID}} {{.Names}} {{.Status}}'
echo "volume: $(db_volume "$after")"
check "a new container was created" [ -n "$after" -a "$after" != "$before" ]
check "the same volume is mounted" [ "$(db_volume "$after")" = "$volume_before" ]
check "the issue is still there" read_back

if [ "$full" = 1 ]; then
  step "Remove and redeploy the whole stack"
  run "$ROOT/scripts/teardown.sh"
  run "$ROOT/scripts/deploy.sh"
  login >/dev/null
  check "the issue survived the redeploy" read_back
fi

finish
