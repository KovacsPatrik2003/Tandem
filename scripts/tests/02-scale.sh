#!/usr/bin/env bash
# 02 Scaling: API 2 -> 3 replicas, all healthy, the load balancer reaches all three; then back to 2.
set -uo pipefail
. "$(dirname "$0")/lib.sh"
start_evidence 02-scale "Test 02 - scaling the stateless API service from 2 to 3 replicas"

check "login succeeds" login

step "Scale up"
run docker service scale --detach=true "$API_SERVICE=3"
check "3/3 replicas running and healthy" wait_converged "$API_SERVICE" 180
run docker service ps "$API_SERVICE" --filter desired-state=running
# nginx re-resolves tasks.api every 5 s.
sleep 6

step "30 requests through the web entry point"
for _ in $(seq 1 30); do
  api GET /system/info
  echo "$STATUS $SERVED"
done > "$WORK/answers"
awk '{ print $2 }' "$WORK/answers" | sort | uniq -c
check "every request succeeded" [ "$(awk '$1 != 200' "$WORK/answers" | wc -l | tr -d ' ')" = 0 ]
check "3 different API replicas answered" [ "$(awk '{ print $2 }' "$WORK/answers" | sort -u | wc -l | tr -d ' ')" = 3 ]

step "Scale back"
run docker service scale --detach=true "$API_SERVICE=2"
check "back to 2/2" wait_converged "$API_SERVICE" 120
run docker service ls --filter "name=$API_SERVICE"

finish
