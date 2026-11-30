#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/../.." && pwd)"

PYTHON_BIN="$(command -v python || command -v python3 || true)"
if [ -z "$PYTHON_BIN" ]; then
    echo "error: python or python3 is required to run the suppression audit." >&2
    exit 2
fi

"$PYTHON_BIN" "${REPO_ROOT}/scripts/lint/check-suppressions.py" "$@"
