# Shared helpers for the Swarm tests. Sourced by NN-*.sh; works with macOS bash 3.2.
# Every test writes its full output (commands + results) to docs/evidence/NN-<name>.txt and ends with
# "RESULT: PASS" or "RESULT: FAIL". Login: TANDEM_TEST_EMAIL / TANDEM_TEST_PASSWORD.

. "$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/lib.sh"
require docker curl jq
load_env

BASE_URL="${BASE_URL:-http://127.0.0.1:$WEB_PORT}"
API_SERVICE="${STACK_NAME}_api"
WEB_SERVICE="${STACK_NAME}_web"
DB_SERVICE="${STACK_NAME}_db"
EVIDENCE_DIR="$ROOT/docs/evidence"
FAILURES=0
WORK="$(mktemp -d)"
JAR="$WORK/cookies"
trap 'rm -rf "$WORK"' EXIT

# start_evidence <NN-name> <title>: from here on everything is also written to the evidence file.
start_evidence() {
  mkdir -p "$EVIDENCE_DIR"
  exec > >(tee "$EVIDENCE_DIR/$1.txt") 2>&1
  echo "# $2"
  echo "# $(date -u '+%Y-%m-%dT%H:%M:%SZ') · stack $STACK_NAME · $BASE_URL · $(docker info --format '{{.Name}}')"
}

step() { printf '\n== %s\n' "$*"; }

# run <command...>: prints the command, then its output.
run() {
  printf '$ %s\n' "$*"
  "$@"
}

# check <description> <command...>: records a passed or failed assertion.
check() {
  local description="$1"
  shift
  if "$@"; then
    echo "  [ok]   $description"
  else
    echo "  [FAIL] $description"
    FAILURES=$((FAILURES + 1))
  fi
}

finish() {
  echo
  if [ "$FAILURES" -eq 0 ]; then
    echo "RESULT: PASS"
    exit 0
  fi
  echo "RESULT: FAIL ($FAILURES failed check(s))"
  exit 1
}

# api <METHOD> <path> [json]: sets STATUS, BODY and SERVED (the X-Served-By API replica). Uses the cookie jar.
api() {
  local data=()
  if [ $# -ge 3 ]; then data=(-H 'Content-Type: application/json' --data "$3"); fi
  STATUS="$(curl -s -o "$WORK/body" -D "$WORK/headers" -w '%{http_code}' --max-time 20 \
    -b "$JAR" -c "$JAR" -X "$1" ${data[@]+"${data[@]}"} "$BASE_URL/api$2" || true)"
  BODY="$(cat "$WORK/body" 2>/dev/null || true)"
  SERVED="$(grep -i '^x-served-by:' "$WORK/headers" 2>/dev/null | tail -1 | cut -d' ' -f2 | tr -d '\r' || true)"
}

login() {
  : "${TANDEM_TEST_EMAIL:?set TANDEM_TEST_EMAIL}" "${TANDEM_TEST_PASSWORD:?set TANDEM_TEST_PASSWORD}"
  api POST /auth/login "$(jq -n --arg e "$TANDEM_TEST_EMAIL" --arg p "$TANDEM_TEST_PASSWORD" \
    '{email: $e, password: $p}')"
  echo "login as $TANDEM_TEST_EMAIL -> HTTP $STATUS (served by $SERVED)"
  [ "$STATUS" = 200 ]
}

# Unique, valid project key: a letter followed by 7 upper-case letters/digits.
unique_key() {
  printf 'T%s' "$(openssl rand -hex 4 | tr 'a-f' 'A-F' | cut -c1-7)"
}

create_project() { # create_project <key>
  api POST /projects "$(jq -n --arg k "$1" '{key: $k, name: ("Test " + $k)}')"
  echo "create project $1 -> HTTP $STATUS"
  [ "$STATUS" = 201 ] || [ "$STATUS" = 200 ]
}

create_issue() { # create_issue <key> <title>; sets ISSUE_NUMBER
  api POST "/projects/$1/issues" "$(jq -n --arg t "$2" \
    '{title: $t, type: "Task", priority: "Medium", status: "Todo", description: "Swarm test"}')"
  ISSUE_NUMBER="$(printf '%s' "$BODY" | jq -r '.number // empty' 2>/dev/null || true)"
  echo "create issue '$2' -> HTTP $STATUS, $1-$ISSUE_NUMBER (served by $SERVED)"
  [ "$STATUS" = 201 ] || [ "$STATUS" = 200 ]
}

# Container of the task whose hostname is e.g. tandemswarm_api.2 (task name tandemswarm_api.2.<id>).
container_of_instance() {
  docker ps --filter "label=com.docker.swarm.service.name=$API_SERVICE" \
    --format '{{.ID}} {{.Label "com.docker.swarm.task.name"}}' |
    awk -v p="$1." 'index($2, p) == 1 { print $1; exit }'
}

# Background request loop: GET <path> every 0.2 s, one "<epoch> <status> <served-by>" line per request.
start_load() { # start_load <path> <outfile>
  (
    while :; do
      code="$(curl -s -o /dev/null -D "$WORK/load-headers" -w '%{http_code}' --max-time 15 \
        -b "$JAR" "$BASE_URL/api$1" || echo 000)"
      served="$(grep -i '^x-served-by:' "$WORK/load-headers" 2>/dev/null | cut -d' ' -f2 | tr -d '\r')"
      echo "$(date +%s) $code ${served:--}"
      sleep 0.2
    done
  ) > "$2" &
  LOAD_PID=$!
}

stop_load() {
  kill "$LOAD_PID" 2>/dev/null || true
  wait "$LOAD_PID" 2>/dev/null || true
}

# summarize_load <file>: prints totals; sets LOAD_TOTAL and LOAD_ERRORS (anything but 200).
summarize_load() {
  LOAD_TOTAL="$(wc -l < "$1" | tr -d ' ')"
  LOAD_ERRORS="$(awk '$2 != 200' "$1" | wc -l | tr -d ' ')"
  echo "requests: $LOAD_TOTAL, non-200: $LOAD_ERRORS"
  echo "answers per API replica:"
  awk '{ print $3 }' "$1" | sort | uniq -c
  if [ "$LOAD_ERRORS" != 0 ]; then
    echo "failed requests:"
    awk '$2 != 200' "$1" | head -20
  fi
}
