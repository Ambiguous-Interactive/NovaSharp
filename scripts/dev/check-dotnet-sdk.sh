#!/usr/bin/env bash
# Verifies that `dotnet` on PATH resolves the SDK pinned in global.json, so hooks fail with
# setup guidance instead of a misleading tool or formatting error.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$repo_root"

required="$(sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' global.json | head -n 1)"

if ! command -v dotnet >/dev/null 2>&1; then
  printf '%s\n' "[dotnet-sdk] dotnet is not on PATH; install .NET SDK ${required} (see global.json)." >&2
  exit 1
fi

if dotnet --version >/dev/null 2>&1; then
  exit 0
fi

{
  printf '%s\n' "[dotnet-sdk] $(command -v dotnet) cannot resolve .NET SDK ${required} from global.json."
  printf '%s\n' "[dotnet-sdk] Installed SDKs:"
  dotnet --list-sdks 2>/dev/null | sed 's/^/[dotnet-sdk]   /' || true
  printf '%s\n' "[dotnet-sdk] Rebuild the devcontainer (its Dockerfile installs the pinned SDK) or put a"
  printf '%s\n' "[dotnet-sdk] matching SDK first on PATH, for example:"
  printf '%s\n' "[dotnet-sdk]   export DOTNET_ROOT=\"\$HOME/.dotnet\" PATH=\"\$HOME/.dotnet:\$PATH\""
} >&2
exit 1
