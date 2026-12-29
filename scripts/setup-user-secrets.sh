#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(dirname "$SCRIPT_DIR")"
PROJECT_PATH="$REPO_ROOT/StackDuel.Server/StackDuel.Server.csproj"
SKIP_TOKEN="__SKIP__"

if ! command -v dotnet >/dev/null 2>&1; then
  echo "dotnet CLI was not found in PATH." >&2
  exit 1
fi

if [ ! -f "$PROJECT_PATH" ]; then
  echo "Could not find project at $PROJECT_PATH" >&2
  exit 1
fi

read_value() {
  local prompt="$1"
  local default_value="${2-}"
  local secret="${3-false}"
  local value=""

  if [ -n "$default_value" ]; then
    prompt="$prompt [$default_value]"
  fi

  if [ "$secret" = "true" ]; then
    read -r -s -p "$prompt: " value
    echo >&2
  else
    read -r -p "$prompt: " value
  fi

  if [ "$value" = "skip" ] || [ "$value" = "SKIP" ]; then
    printf '%s' "$SKIP_TOKEN"
    return
  fi

  if [ -z "$value" ]; then
    printf '%s' "$default_value"
    return
  fi

  printf '%s' "$value"
}

set_secret() {
  local key="$1"
  local value="$2"

  if [ "$value" = "$SKIP_TOKEN" ] || [ -z "$value" ]; then
    echo "Skipping $key"
    return
  fi

  dotnet user-secrets set --project "$PROJECT_PATH" "$key" "$value" >/dev/null
  echo "Set $key"
}

echo "Configure StackDuel.Server user secrets."
echo "StackDuel.DbMigrator shares the same UserSecretsId, so it picks these up too."
echo "Press Enter to accept a default, or type 'skip' to leave a key unchanged."
echo

auth0_domain="$(read_value 'Auth0 Domain (e.g. your-tenant.us.auth0.com, no https://)' '')"
set_secret 'Auth0:Domain' "$auth0_domain"

auth0_audience="$(read_value "Auth0 Audience (your API's identifier in Auth0)" '')"
set_secret 'Auth0:Audience' "$auth0_audience"

connection="$(read_value 'Postgres connection string' 'Host=localhost;Port=5432;Database=stackduel;Username=postgres;Password=postgres')"
set_secret 'ConnectionStrings:DefaultConnection' "$connection"

echo
echo "Done. Verify with: dotnet user-secrets list --project StackDuel.Server"
