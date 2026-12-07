#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# Scripts live two levels below the repository root. Do not ask git: hooks in
# linked worktrees export GIT_DIR, which makes `git rev-parse --show-toplevel`
# report the current directory instead of the checkout.
repo_root="$(dirname "$(dirname "$script_dir")")"
cd "$repo_root"

dotnet tool restore

echo "[autofix] Running CSharpier..."
dotnet tool run csharpier format . >/dev/null

PYTHON_BIN="${PYTHON:-python3}"

echo "[autofix] Formatting Markdown across the repo..."
"$PYTHON_BIN" scripts/ci/format_markdown.py --fix --all

echo "[autofix] Verifying Markdown formatting after fixes..."
"$PYTHON_BIN" scripts/ci/format_markdown.py --check --all
