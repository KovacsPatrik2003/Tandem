#!/usr/bin/env bash
# 01 Functional: log in through the web entry point, create a project and an issue, read them back.
set -uo pipefail
. "$(dirname "$0")/lib.sh"
start_evidence 01-functional "Test 01 - functional: create and read back data through the web service"

step "Stack"
run docker stack services "$STACK_NAME"

step "Login"
check "login succeeds" login

key="$(unique_key)"
title="Functional test issue $(date -u +%H:%M:%S)"
step "Create project $key and issue"
check "project created" create_project "$key"
check "issue created" create_issue "$key" "$title"

step "Read back"
api GET "/projects/$key/issues/$ISSUE_NUMBER"
echo "GET /api/projects/$key/issues/$ISSUE_NUMBER -> HTTP $STATUS (served by $SERVED)"
printf '%s' "$BODY" | jq '{key, number, title, status, type, priority}' 2>/dev/null
check "issue is returned" [ "$STATUS" = 200 ]
check "title matches" [ "$(printf '%s' "$BODY" | jq -r .title 2>/dev/null)" = "$title" ]

api GET /issues
check "issue appears in the issue list (backlog)" \
  [ "$(printf '%s' "$BODY" | jq --arg k "$key" --arg t "$title" \
    '[.[] | select(.title == $t and .projectKey == $k)] | length' 2>/dev/null)" = 1 ]

finish
