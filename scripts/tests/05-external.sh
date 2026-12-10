#!/usr/bin/env bash
# 05 External access: the public HTTPS address (PUBLIC_URL, default https://tandem.kopa-app.com) reaches this
# Swarm stack. The X-Served-By headers prove that the answer comes from the stack's web and API replicas.
# Also open the URL on a phone over mobile data and keep a screenshot in docs/evidence/.
set -uo pipefail
. "$(dirname "$0")/lib.sh"
start_evidence 05-external "Test 05 - public HTTPS access through $PUBLIC_URL"

status() { curl -s -o /dev/null -w '%{http_code}' --max-time 20 "$@"; }

step "Health (nginx of the stack answers \"ok\")"
body="$(curl -s --max-time 20 "$PUBLIC_URL/healthz")"
echo "GET $PUBLIC_URL/healthz -> $(status "$PUBLIC_URL/healthz") \"$(printf '%s' "$body" | head -c 40)\""
check "/healthz answers ok over HTTPS" [ "$body" = "ok" ]

step "SPA"
code="$(status "$PUBLIC_URL/")"
echo "GET $PUBLIC_URL/ -> $code"
check "the UI is served" [ "$code" = 200 ]

step "API without login"
curl -s -D "$WORK/headers" -o /dev/null --max-time 20 "$PUBLIC_URL/api/auth/me"
grep -iE '^(HTTP|x-served-by)' "$WORK/headers" | tr -d '\r'
check "the API answers 401 without a session" grep -qE '^HTTP/[0-9.]+ 401' "$WORK/headers"
check "answered by a replica of stack $STACK_NAME" grep -qi "^x-served-by: ${STACK_NAME}_api\." "$WORK/headers"

finish
