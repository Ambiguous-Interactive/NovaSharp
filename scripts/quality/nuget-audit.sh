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

# dotnet list package exits successfully even when it finds vulnerabilities, so
# the JSON is parsed by a dedicated checker that owns the failure policy.
dotnet list "$TARGET" package \
    --vulnerable \
    --include-transitive \
    --format json \
    --no-restore \
    >"$OUTPUT_FILE"

python3 "${SCRIPT_DIR}/check_nuget_audit.py" "$OUTPUT_FILE"
