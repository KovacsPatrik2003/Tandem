#!/usr/bin/env bash
# 06 The examiner's test: log in, kill exactly the API replica that served the login, then keep using the same
# session. Expected: no 401 (the cookie is valid on every replica: data protection keys live in the database)
# and no 5xx (nginx moves on to the other replica).
set -uo pipefail
. "$(dirname "$0")/lib.sh"
start_evidence 06-session-failover "Test 06 - the session survives killing the API replica that issued it"

check "API starts at 2/2" wait_converged "$API_SERVICE" 60
check "login succeeds" login
victim="$SERVED"
container="$(container_of_instance "$victim")"
echo "login served by $victim (container $container)"
check "the serving container is found" [ -n "$container" ]

step "Kill $victim"
run docker kill "$container"

step "20 GETs and 1 POST with the same cookie"
: > "$WORK/answers"
for i in $(seq 1 20); do
  case $((i % 3)) in
    0) path=/auth/me ;;
    1) path=/projects ;;
    2) path=/system/info ;;
  esac
  api GET "$path"
  echo "GET  $path -> $STATUS ($SERVED)" | tee -a "$WORK/answers"
  sleep 0.2
done
key="$(unique_key)"
create_project "$key" >/dev/null
echo "POST /projects -> $STATUS ($SERVED)" | tee -a "$WORK/answers"

check "no 401 (still logged in)" sh -c "! grep -q -- '-> 401' '$WORK/answers'"
check "no 5xx / network error" sh -c "! grep -qE -- '-> (5[0-9][0-9]|000)' '$WORK/answers'"
check "every request succeeded" [ "$(grep -cE -- '-> 20[01] ' "$WORK/answers")" = 21 ]
check "answers came from another replica" sh -c "grep -v -- '($victim)' '$WORK/answers' | grep -q ."

step "Swarm replaces the killed task"
check "API back to 2/2" wait_converged "$API_SERVICE" 120
run docker service ps "$API_SERVICE" | head -6

finish
