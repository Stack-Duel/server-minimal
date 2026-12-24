#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(dirname "$SCRIPT_DIR")"
PROJECT_PATH="$REPO_ROOT/StackDuel.DbMigrator/StackDuel.DbMigrator.csproj"

if [ ! -f "$PROJECT_PATH" ]; then
  echo "Could not find project at $PROJECT_PATH" >&2
  exit 1
fi

show_help() {
  cat <<'USAGE'
StackDuel database commands

  migrate [--dry-run] [--create-database]   Apply schema and reference scripts
  seed [--dev] [--e2e] [--dry-run]          Apply throwaway data
  status                                    Show applied and pending scripts
  baseline [--yes]                          Journal pending scripts without running them
  reset --force [--dev] [--e2e]             Drop every table, then migrate from scratch
  grant-admin <username>                    Add an existing user to the admin group
  new-script <group> <name>                 Create a dated empty script (schema|reference|dev|e2e)

  fresh                                     reset --force --dev, for a clean local database
  pending                                   migrate --dry-run, lists what would run

  Every command accepts -c <connection> and -v. Without -c the connection resolves from
  ConnectionStrings__DefaultConnection, then user secrets, then appsettings.json.

Examples:
  ./scripts/db.sh new-script schema CreateUsersTable
  ./scripts/db.sh migrate
  ./scripts/db.sh status -v
USAGE
}

run_migrator() {
  echo "dbmigrator $*" >&2
  exec dotnet run --project "$PROJECT_PATH" -- "$@"
}

command_name="${1-help}"
shift || true

case "$command_name" in
  help | --help | -h)
    show_help
    ;;
  fresh)
    run_migrator reset --force --dev "$@"
    ;;
  pending)
    run_migrator migrate --dry-run "$@"
    ;;
  migrate | seed | status | baseline | reset | grant-admin | new-script)
    run_migrator "$command_name" "$@"
    ;;
  *)
    echo "Unknown command: $command_name" >&2
    echo >&2
    show_help >&2
    exit 1
    ;;
esac
