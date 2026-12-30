# Scripts

Helper scripts live under this directory so contributors can find tooling without hunting through the repo root. Subfolders group related commands:

## Quick Start (Development)

For fast iterative development, use the quick build and test scripts:

```bash
# Quick incremental build (interpreter only, ~3-5x faster)
./scripts/build/quick.sh

# Run tests with filtering
./scripts/test/quick.sh Floor              # Methods containing "Floor"
./scripts/test/quick.sh -c MathModule      # Classes containing "MathModule"
./scripts/test/quick.sh -c Math -m Floor   # Combined filter
./scripts/test/quick.sh --no-build Floor   # Skip build step
```

## Folder Index

- `coverage/` — Coverlet + ReportGenerator wrappers (`coverage.ps1` / `coverage.sh`) that build the solution, run the interpreter tests, and publish Markdown/HTML/JSON summaries into `artifacts/coverage` + `docs/coverage/latest`.
- `quality/` — Analyzer timing and build-time safety gates: analyzer report and manifest/budget enforcement (`analyzer-report.sh`, `check_analyzer_manifest.py`), NuGet vulnerability audit and fail-closed parser (`nuget-audit.sh`, `check_nuget_audit.py`, `test_nuget_audit.py`), and positive controls for central package management, banned APIs, and public APIs (`test_build_gates.py`). Used by the `analyzer-report` and weekly `NuGet audit` CI jobs.
- `benchmarks/` — Helpers for running the runtime + same-run comparison BenchmarkDotNet suites (`run-benchmarks.ps1` / `run-benchmarks.sh`), emitting the Phase A0 scoreboard (`run-phase-a0-scoreboard.ps1` / `run-phase-a0-scoreboard.sh`), measuring the A6 string and cold-load exit gates against reference Lua (`measure-a6-exit.py`), adding reference `lua` CLI wall-time context (`run-lua-cli-context.py`), running deterministic callgrind instruction counts and saved-binary A/B (`count-instructions.py`, `ab-arms.py`, `instruction-deltas.py`, `performance-budget.py`, `check-allocation-budget.py` with `WallstopStudios.NovaSharp.PerfScenarios`), keeping `docs/Performance.md` up to date, and rendering `artifacts/benchmark-deltas.md` with external runtime and optional self-baseline deltas. CI integration via `.github/workflows/benchmarks.yml` stores historical benchmark data, enforces the fast PR deterministic-allocation ratchet, and posts the aggregate delta comment on benchmark PRs; `.github/workflows/instruction-count.yml` runs the nightly/manual deterministic instruction + allocation budget, paired timing, and null-arm MDE lane.
- `build/` — Cross-platform build helpers including `quick.sh` for fast development builds and `build.ps1` / `build.sh` for CI.
- `test/` — Filtered interpreter tests and the [Docker-backed devcontainer startup check](test/README.md).
- `tests/` — Lua specification parity harnesses, the aggregate Lua comparison report renderer (`render-lua-comparison-report.py`), and test utilities.
- `packaging/` — NuGet and Unity package builders (`build-unity-package.ps1` / `build-unity-package.sh`) that produce UPM-compatible packages. CI integration via `.github/workflows/nuget-publish.yml` handles NuGet.org and GitHub Packages publishing.
- `ci/` — Repository health guards (e.g., README/link enforcement, GitHub Pages Liquid syntax) that run locally or in CI before builds/tests execute.
- `dev/` — Local developer utilities, including the shared pre-commit hook installer/driver, the .NET SDK check the hooks run before any `dotnet` command (`check-dotnet-sdk.sh`), and GitHub CLI authentication helpers for either the current shell or every shell in the current container.
- `branding/` — Guardrail scripts (e.g., `ensure-novasharp-branding.sh`) that prevent regressions to the legacy brand.
- `lint/` — Static and deterministic behavior checks that enforce test isolation patterns, guard VM hot paths against new allocation traps, require rule IDs and justifications for C# suppressions, and keep developer tooling, the devcontainer lifecycle and home-directory volumes, and the AI-backend launcher contract aligned. `test_check_tooling_consistency.py` unit-tests the tooling checker's volume and script-root rules.
- `modernization/` — One-off helpers such as `generate-moonsharp-audit.ps1` used during the modernization campaign.

## Usage Guidelines

1. Run scripts from the repository root so relative paths resolve correctly.
1. Prefer `pwsh` for PowerShell scripts on Windows/Linux/macOS; when PowerShell is unavailable, provide a Bash/Python equivalent and document the fallback in this folder. Python-based utilities rely on `requirements.tooling.txt`, so run `python -m pip install -r requirements.tooling.txt` once per clone.
1. When introducing a new script:
   - Place it in the appropriate subfolder.
   - Add usage, prerequisites, and sample commands to the subfolder README (and link to it from here if needed).
   - Update `docs/Testing.md`, `docs/Modernization.md`, or other relevant guides so end users know the script exists.
1. Keep scripts idempotent and CI-safe—avoid modifying developer machines or requiring elevated privileges.

Need another folder? Create it under `scripts/` with a short README following the conventions above.
