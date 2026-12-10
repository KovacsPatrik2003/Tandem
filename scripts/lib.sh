# Shared helpers for the Swarm scripts. Sourced, not executed. Works with macOS bash 3.2.

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

# swarm.env holds the non-secret deploy settings; variables already set in the shell win.
load_env() {
  if [ -f "$ROOT/swarm.env" ]; then
    while IFS='=' read -r key value; do
      case "$key" in '' | \#* | *[!A-Za-z0-9_]*) continue ;; esac
      if ! eval "[ -n \"\${$key+x}\" ]"; then export "$key=$value"; fi
    done < "$ROOT/swarm.env"
  fi
  export STACK_NAME="${STACK_NAME:-tandemswarm}"
  export TANDEM_VERSION="${TANDEM_VERSION:-1.0.0}"
  export WEB_PORT="${WEB_PORT:-8080}"
  export PUBLIC_URL="${PUBLIC_URL:-https://tandem.kopa-app.com}"
}

info() { printf '\033[1;34m==>\033[0m %s\n' "$*"; }
warn() { printf '\033[1;33mwarning:\033[0m %s\n' "$*" >&2; }
die() { printf '\033[1;31merror:\033[0m %s\n' "$*" >&2; exit 1; }

require() {
  for tool in "$@"; do
    command -v "$tool" >/dev/null 2>&1 || die "'$tool' is required but not installed"
  done
}

# "2/2" -> prints running and desired replicas of a service ("" if the service does not exist).
service_replicas() {
  docker service ls --format '{{.Name}} {{.Replicas}}' | awk -v s="$1" '$1 == s { print $2 }'
}

# Swarm reports a task as running only after its healthcheck passed, so "n/n" means n healthy replicas.
service_converged() {
  local replicas running desired
  replicas="$(service_replicas "$1")"
  [ -n "$replicas" ] || return 1
  running="${replicas%%/*}"
  desired="${replicas#*/}"
  [ "$running" = "$desired" ] && [ "$desired" != 0 ]
}

# wait_converged <service> [timeout seconds]
wait_converged() {
  local service="$1" timeout="${2:-180}" waited=0
  until service_converged "$service"; do
    if [ "$waited" -ge "$timeout" ]; then
      warn "$service did not converge within ${timeout}s ($(service_replicas "$service"))"
      return 1
    fi
    sleep 2
    waited=$((waited + 2))
  done
}

# Running container IDs of a service's tasks on this node.
service_containers() {
  docker ps -q --filter "label=com.docker.swarm.service.name=$1"
}
