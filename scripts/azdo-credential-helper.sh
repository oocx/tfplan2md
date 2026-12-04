#!/usr/bin/env bash
# Git credential helper for Azure DevOps using Azure CLI tokens.
#
# Replaces the Windows Git Credential Manager in WSL environments where
# the Windows .exe binary cannot be executed (e.g. WSL interop is disabled).
# Obtains ephemeral OAuth tokens from Azure CLI (az account get-access-token).

set -euo pipefail

_azdo_helper_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=scripts/env-paths.sh
. "$_azdo_helper_dir/env-paths.sh"

case "${1:-}" in
  get)
    # Read and discard stdin fields (protocol, host, etc.)
    while IFS= read -r line; do
      [[ -z "$line" ]] && break
    done

    token="${AZURE_DEVOPS_EXT_PAT:-${AZDO_UAT_TOKEN:-}}"
    if [[ -z "$token" ]] && command -v az >/dev/null 2>&1; then
      token="$(az account get-access-token \
        --resource 499b84ac-1321-427f-aa17-267ca6975798 \
        --query accessToken --output tsv 2>/dev/null || true)"
    fi

    if [[ -n "$token" ]]; then
      printf 'username=%s\npassword=%s\n' "azdo-token" "$token"
    fi
    ;;
  store|erase)
    # No-op: tokens are ephemeral
    ;;
esac
