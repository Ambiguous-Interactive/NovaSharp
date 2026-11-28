#!/usr/bin/env bash
# Measure Roslyn analyzer execution time and enforce the committed manifest budget.
#
# Usage:
#   dotnet restore src/NovaSharp.sln --locked-mode
#   ./scripts/quality/analyzer-report.sh
#
# Artifacts:
#   artifacts/analyzer-report.log   full diagnostic build log
#   artifacts/analyzer-report.json  parsed analyzer report consumed by CI and the checker

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/../.." && pwd)"

SOLUTION="${ANALYZER_REPORT_SOLUTION:-${REPO_ROOT}/src/NovaSharp.sln}"
CONFIGURATION="${ANALYZER_REPORT_CONFIGURATION:-Release}"
OUTPUT_DIR="${ANALYZER_REPORT_OUTPUT_DIR:-${REPO_ROOT}/artifacts}"

usage() {
    cat <<'EOF'
Usage: ./scripts/quality/analyzer-report.sh [options]

Options:
  --configuration <name>  Build configuration (default: Release)
  --solution <path>       Solution or project to build (default: src/NovaSharp.sln)
  --output-dir <path>     Artifact directory (default: artifacts)
  -h, --help              Show this help

Run `dotnet restore` first; the build deliberately uses --no-restore so restore
time does not pollute the measurement.
EOF
}

while (($# > 0)); do
    case "$1" in
        --configuration)
            if (($# < 2)); then
                echo "error: --configuration requires a value." >&2
                exit 2
            fi
            CONFIGURATION="$2"
            shift 2
            ;;
        --solution)
            if (($# < 2)); then
                echo "error: --solution requires a value." >&2
                exit 2
            fi
            SOLUTION="$2"
            shift 2
            ;;
        --output-dir)
            if (($# < 2)); then
                echo "error: --output-dir requires a value." >&2
                exit 2
            fi
            OUTPUT_DIR="$2"
            shift 2
            ;;
        -h | --help)
            usage
            exit 0
            ;;
        *)
            echo "Unknown option: $1" >&2
            usage >&2
            exit 2
            ;;
    esac
done

LOG_FILE="${OUTPUT_DIR}/analyzer-report.log"
REPORT_FILE="${OUTPUT_DIR}/analyzer-report.json"

for command in dotnet python3; do
    if ! command -v "$command" >/dev/null 2>&1; then
        echo "error: $command is required to measure analyzer time." >&2
        exit 1
    fi
done

if [[ ! -f "$SOLUTION" ]]; then
    echo "error: solution not found: $SOLUTION" >&2
    exit 1
fi

mkdir -p "$OUTPUT_DIR"

start_ms="$(python3 -c 'import time; print(int(time.time() * 1000))')"
set +e
dotnet build "$SOLUTION" \
    -c "$CONFIGURATION" \
    --no-restore \
    --no-incremental \
    -p:ReportAnalyzer=true \
    -v:diag \
    >"$LOG_FILE" 2>&1
build_status=$?
set -e
end_ms="$(python3 -c 'import time; print(int(time.time() * 1000))')"
build_ms=$((end_ms - start_ms))

python3 "${REPO_ROOT}/scripts/quality/analyzer_report.py" \
    --log "$LOG_FILE" \
    --output "$REPORT_FILE" \
    --build-ms "$build_ms" \
    --build-exit-code "$build_status"

if ((build_status != 0)); then
    echo "error: dotnet build failed with exit code ${build_status}; see ${LOG_FILE}." >&2
    echo "If this is a fresh checkout, run 'dotnet restore ${SOLUTION} --locked-mode' first." >&2
    tail -n 40 "$LOG_FILE" >&2
    exit "$build_status"
fi

python3 "${REPO_ROOT}/scripts/quality/check_analyzer_manifest.py" "$REPORT_FILE"
