#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# Scripts live two levels below the repository root. Do not ask git: hooks in
# linked worktrees export GIT_DIR, which makes `git rev-parse --show-toplevel`
# report the current directory instead of the checkout.
repo_root="$(dirname "$(dirname "$script_dir")")"
cd "$repo_root"

dotnet tool restore
if ! dotnet tool run csharpier check .; then
  echo "CSharpier formatting issues detected. Run 'dotnet tool run csharpier format .' to fix." >&2
  exit 1
fi
