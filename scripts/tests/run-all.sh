#!/usr/bin/env bash
# Runs the Swarm tests in order and prints a summary; evidence goes to docs/evidence/.
#   TANDEM_TEST_EMAIL=admin@example.com TANDEM_TEST_PASSWORD=... scripts/tests/run-all.sh [--no-external]
# --no-external skips 05 (public domain), e.g. in CI.
set -uo pipefail
dir="$(cd "$(dirname "$0")" && pwd)"

external=1
[ "${1:-}" = "--no-external" ] && external=0

tests="01-functional 02-scale 03-failover 04-persistence"
[ "$external" = 1 ] && tests="$tests 05-external"
tests="$tests 06-session-failover"

summary=""
failed=0
for test in $tests; do
  printf '\n\033[1m########## %s ##########\033[0m\n' "$test"
  if "$dir/$test.sh"; then
    summary="$summary\n  PASS  $test"
  else
    summary="$summary\n  FAIL  $test"
    failed=$((failed + 1))
  fi
done

printf '\nSummary:%b\n' "$summary"
[ "$failed" -eq 0 ]
