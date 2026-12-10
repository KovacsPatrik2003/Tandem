#!/usr/bin/env bash
# 03 Fault tolerance: a logged-in GET loop (5 requests/s) runs through the web entry point while an API container
# is killed (SIGKILL), stopped gracefully (SIGTERM) and while the service is scaled to 1 and back.
# Expected: Swarm replaces the task (old one Failed/Shutdown, new one Running) and the loop sees 0 errors.
set -uo pipefail
. "$(dirname "$0")/lib.sh"
start_evidence 03-failover "Test 03 - fault tolerance: API container killed / stopped / scaled down under load"

check "login succeeds" login
check "API starts at 2/2" wait_converged "$API_SERVICE" 60

# phase <name> <action...>: runs the action under load and measures the time until 2/2 again.
phase() {
  local name="$1" started finished
  shift
  step "$name"
  start_load /projects "$WORK/load-$name"
  sleep 3
  started="$(date +%s)"
  "$@"
  sleep 1
  wait_converged "$API_SERVICE" 120
  finished="$(date +%s)"
  sleep 3
  stop_load
  echo "back to $(service_replicas "$API_SERVICE") after $((finished - started)) s"
  run docker service ps "$API_SERVICE" | head -8
  summarize_load "$WORK/load-$name"
  check "$name: 0 failed requests" [ "$LOAD_ERRORS" = 0 ]
  check "$name: service back to 2/2" service_converged "$API_SERVICE"
}

kill_one() {
  local container
  container="$(service_containers "$API_SERVICE" | head -1)"
  run docker "$1" "$container"
}

scale_down_and_up() {
  run docker service scale --detach=true "$API_SERVICE=1"
  wait_converged "$API_SERVICE" 60
  sleep 5
  run docker service scale --detach=true "$API_SERVICE=2"
}

phase "docker-kill" kill_one kill
phase "docker-stop" kill_one stop
phase "scale-to-1" scale_down_and_up

step "Task history (replaced tasks are Failed / Shutdown)"
run docker service ps "$API_SERVICE" --format '{{.Name}} {{.CurrentState}} {{.DesiredState}} {{.Error}}' | head -12
check "a replaced task is listed as Failed or Shutdown" \
  sh -c "docker service ps '$API_SERVICE' --format '{{.DesiredState}}' | grep -q Shutdown"

finish
