#!/usr/bin/env bash
# Creates the stack's Docker secrets that do not exist yet. Values come from the environment if set
# (DB_PASSWORD, ADMIN_PASSWORD, OKTATO_PASSWORD), otherwise they are random; generated user passwords are
# printed once, so note them. Existing secrets are left alone (a secret's value cannot change: remove the stack
# and the secret first). Note: the database password only takes effect when the volume is first initialized.
set -euo pipefail
. "$(dirname "$0")/lib.sh"
require docker openssl

# Meets the Identity password rules: >= 8 characters with upper case, lower case, digit and symbol.
random_password() {
  printf 'Tnd-%s-7!' "$(openssl rand -base64 24 | tr -dc 'A-Za-z0-9' | cut -c1-16)"
}

# create_secret <name> <value from env or empty> <print generated value: 0|1>
create_secret() {
  local name="$1" value="$2" show="$3" generated=0
  if docker secret inspect "$name" >/dev/null 2>&1; then
    info "exists:  $name"
    return
  fi
  if [ -z "$value" ]; then
    value="$(random_password)"
    generated=1
  fi
  # printf '%s': no trailing newline in the secret file.
  printf '%s' "$value" | docker secret create "$name" - >/dev/null
  info "created: $name"
  if [ "$generated" = 1 ] && [ "$show" = 1 ]; then
    printf '         password: %s\n' "$value"
  fi
}

create_secret db_password "${DB_PASSWORD:-}" 0
create_secret seed_admin_password "${ADMIN_PASSWORD:-}" 1
create_secret seed_oktato_password "${OKTATO_PASSWORD:-}" 1

docker secret ls
