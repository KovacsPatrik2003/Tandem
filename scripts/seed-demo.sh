#!/usr/bin/env bash
# Demo data through the public API: a DEMO project with a few issues. Safe to run again (skips if it exists).
#   TANDEM_TEST_EMAIL=admin@example.com TANDEM_TEST_PASSWORD=... scripts/seed-demo.sh
set -euo pipefail
. "$(dirname "$0")/lib.sh"
require curl jq
load_env

base="${BASE_URL:-http://127.0.0.1:$WEB_PORT}"
: "${TANDEM_TEST_EMAIL:?set TANDEM_TEST_EMAIL}" "${TANDEM_TEST_PASSWORD:?set TANDEM_TEST_PASSWORD}"
jar="$(mktemp)"
trap 'rm -f "$jar"' EXIT

post() { # post <path> <json> -> HTTP status
  curl -s -o /dev/null -w '%{http_code}' -b "$jar" -c "$jar" \
    -H 'Content-Type: application/json' --data "$2" "$base/api$1"
}

status="$(post /auth/login "$(jq -n --arg e "$TANDEM_TEST_EMAIL" --arg p "$TANDEM_TEST_PASSWORD" \
  '{email: $e, password: $p}')")"
[ "$status" = 200 ] || die "login failed ($status)"

status="$(post /projects '{"key":"DEMO","name":"Demo","description":"Sample data for the Swarm demo"}')"
case "$status" in
  201 | 200) info "Created project DEMO" ;;
  409) info "Project DEMO already exists, nothing to do"; exit 0 ;;
  *) die "creating the project failed ($status)" ;;
esac

issue() { # issue <title> <type> <priority> <status>
  local body
  body="$(jq -n --arg t "$1" --arg ty "$2" --arg p "$3" --arg s "$4" \
    '{title: $t, type: $ty, priority: $p, status: $s, description: "Created by scripts/seed-demo.sh"}')"
  status="$(post /projects/DEMO/issues "$body")"
  [ "$status" = 201 ] || [ "$status" = 200 ] || die "creating issue '$1' failed ($status)"
  info "Issue: $1"
}

issue "Deploy the stack to Docker Swarm" Story High Done
issue "Scale the API to three replicas" Task Medium InProgress
issue "Kill an API container during the demo" Task High Todo
issue "Open the public URL from a phone" Task Medium Todo
issue "Login page flickers on slow networks" Bug Low Todo
