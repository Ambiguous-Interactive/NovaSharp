#!/usr/bin/env bash
# Fail when any direct or transitive NuGet dependency has a known vulnerability.
#
# Usage:
#   dotnet restore src/NovaSharp.sln --locked-mode
#   ./scripts/quality/nuget-audit.sh [project-or-solution] [output-json]
#
# The audit is intentionally separate from pull-request CI: a newly published
# advisory must not turn an unrelated change red. The scheduled workflow runs
# this script on main every week.

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/../.." && pwd)"

TARGET="${1:-${REPO_ROOT}/src/NovaSharp.sln}"
OUTPUT_FILE="${2:-${REPO_ROOT}/artifacts/nuget-audit.json}"
AUDIT_SOURCE="${NOVASHARP_NUGET_AUDIT_SOURCE:-https://api.nuget.org/v3/index.json}"

usage() {
    cat <<'EOF'
Usage: ./scripts/quality/nuget-audit.sh [project-or-solution] [output-json]

Restore the target first; evaluation is read-only and uses --no-restore.
EOF
}

if [[ "${1:-}" == "-h" || "${1:-}" == "--help" ]]; then
    usage
    exit 0
fi

if [[ ! -e "$TARGET" ]]; then
    echo "error: audit target not found: $TARGET" >&2
    exit 1
fi

for command in dotnet python3; do
    if ! command -v "$command" >/dev/null 2>&1; then
        echo "error: $command is required to run the NuGet audit." >&2
        exit 1
    fi
done

mkdir -p "$(dirname "$OUTPUT_FILE")"
OUTPUT_ERROR_FILE="${OUTPUT_FILE}.err"

# dotnet list package exits successfully even when it finds vulnerabilities, so
# the JSON is parsed by a dedicated checker that owns the failure policy.
set +e
dotnet list "$TARGET" package \
    --vulnerable \
    --include-transitive \
    --format json \
    --no-restore \
    --source "$AUDIT_SOURCE" \
    >"$OUTPUT_FILE" 2>"$OUTPUT_ERROR_FILE"
list_status=$?
set -e

if ((list_status != 0)); then
    echo "error: dotnet list package failed with exit code ${list_status} for ${TARGET}." >&2
    if [[ -s "$OUTPUT_ERROR_FILE" ]]; then
        cat "$OUTPUT_ERROR_FILE" >&2
    fi
    if [[ -s "$OUTPUT_FILE" ]]; then
        echo "dotnet list package output follows:" >&2
        cat "$OUTPUT_FILE" >&2
    fi
    exit "$list_status"
fi

rm -f "$OUTPUT_ERROR_FILE"
python3 "${SCRIPT_DIR}/check_nuget_audit.py" --source "$AUDIT_SOURCE" "$OUTPUT_FILE"
