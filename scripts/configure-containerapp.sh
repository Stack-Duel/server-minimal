#!/usr/bin/env bash
set -euo pipefail

SECRET_NAME="setting-connectionstrings-defaultconnection"
REMOVE_LEGACY="false"

usage() {
  cat <<'USAGE'
Configure a StackDuel container app with the settings server-minimal requires.

Usage:
  ./scripts/configure-containerapp.sh \
    --container-app <name> \
    --resource-group <name> \
    --connection-string <npgsql connection string> \
    --auth0-domain <tenant.us.auth0.com> \
    --auth0-audience <https://api.example> \
    [--remove-legacy-settings]
USAGE
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --container-app) CONTAINER_APP="$2"; shift 2 ;;
    --resource-group) RESOURCE_GROUP="$2"; shift 2 ;;
    --connection-string) CONNECTION_STRING="$2"; shift 2 ;;
    --auth0-domain) AUTH0_DOMAIN="$2"; shift 2 ;;
    --auth0-audience) AUTH0_AUDIENCE="$2"; shift 2 ;;
    --remove-legacy-settings) REMOVE_LEGACY="true"; shift ;;
    -h | --help) usage; exit 0 ;;
    *) echo "Unknown argument: $1" >&2; usage >&2; exit 1 ;;
  esac
done

: "${CONTAINER_APP:?Missing --container-app}"
: "${RESOURCE_GROUP:?Missing --resource-group}"
: "${CONNECTION_STRING:?Missing --connection-string}"
: "${AUTH0_DOMAIN:?Missing --auth0-domain}"
: "${AUTH0_AUDIENCE:?Missing --auth0-audience}"

if ! command -v az >/dev/null 2>&1; then
  echo "Azure CLI was not found in PATH." >&2
  exit 1
fi

account="$(az account show --query name -o tsv 2>/dev/null || true)"
if [[ -z "$account" ]]; then
  echo "Not signed in to Azure. Run: az login" >&2
  exit 1
fi

echo "Subscription: $account"
echo "Container app: $CONTAINER_APP ($RESOURCE_GROUP)"
echo

echo "Storing the connection string as a secret"
az containerapp secret set \
  --name "$CONTAINER_APP" \
  --resource-group "$RESOURCE_GROUP" \
  --secrets "$SECRET_NAME=$CONNECTION_STRING" \
  --output none

echo "Applying environment variables"
az containerapp update \
  --name "$CONTAINER_APP" \
  --resource-group "$RESOURCE_GROUP" \
  --set-env-vars \
    "ConnectionStrings__DefaultConnection=secretref:$SECRET_NAME" \
    "Auth0__Domain=$AUTH0_DOMAIN" \
    "Auth0__Audience=$AUTH0_AUDIENCE" \
  --output none

if [[ "$REMOVE_LEGACY" == "true" ]]; then
  echo "Removing settings this app does not read"
  az containerapp update \
    --name "$CONTAINER_APP" \
    --resource-group "$RESOURCE_GROUP" \
    --remove-env-vars KeyVault__Uri MessageBus__Transport AzureStorage__ConnectionString MessageBus__AzureServiceBus__ConnectionString \
    --output none
fi

echo
echo "Configured environment variables:"
az containerapp show --name "$CONTAINER_APP" --resource-group "$RESOURCE_GROUP" \
  --query "properties.template.containers[0].env[].name" -o tsv

echo
echo "Done. Required keys are ConnectionStrings__DefaultConnection, Auth0__Domain, Auth0__Audience."
