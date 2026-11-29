# Session 232 — Analyzer baseline, manifest, and time budget

## Objective

Start the quality-platform Wave 1 by completing
[#243](https://github.com/Ambiguous-Interactive/NovaSharp/issues/243): make
analyzer loading and cost visible, enforce an analyzer manifest, and commit a
provisional budget.

## Carry-forward audit

- `fix/quality-plan-spelling` was already merged as #258; local `main` matched
  `github/main` at `fe1ccf24`.
- `main` CI checks were green at `fe1ccf24` (46 checks: success, skipped, or
  neutral).
- No open pull requests were present.
- The issue inventory returned 70 open issues on one page (fewer than 100), so
  pagination was exhausted. The gameplay-facing parity backlog remains tracked
  by #124, #125, #138, #169, #175, #176, #192, #199, #201, #207, #208, #212,
  #217, and #229; the plan's current priority is the quality-platform Wave 1.

## Changes

- Added `scripts/quality/analyzer-report.sh` and
  `scripts/quality/analyzer_report.py` to build with
  `-p:ReportAnalyzer=true -v:diag --no-incremental -m:1`, write
  `artifacts/analyzer-report.log`, and parse a deterministic report with
  `buildMs`, `totalAnalyzerMs`, per-analyzer, per-project, and source-generator
  data. Parallel MSBuild output is routed by `TaskId` so interleaved tables are
  attributed correctly.
- Added `scripts/quality/check_analyzer_manifest.py` and
  `docs/quality/analyzer-manifest.json` covering the expected project/target
  compilation matrix, SDK, test, benchmark, and interop analyzer expectations,
  including the interop generator documented as not loaded by the repository
  build.
- Added `docs/quality/analyzer-baseline.json` with the measured baseline and a
  provisional 2x analyzer-time budget.
- Added `scripts/quality/test_analyzer_manifest.py` positive controls for a
  missing report, empty analyzer table, missing expected analyzer, per-project
  and per-target-framework coverage, stale not-loaded expectations, failed
  builds, and budget breaches.
- Added the `analyzer-report` Ubuntu job to `.github/workflows/tests.yml` with
  JSON artifact upload and a failure-only diagnostic log artifact.
- Started `docs/quality/analyzer-policy.md` with the error-only severity,
  adoption lifecycle, suppression, budget, and ownership policy.
- Added `scripts/quality/README.md` and updated the script/documentation indexes.
- Removed completed #243 from the `PLAN.md` Wave 1 list.

## Review fixes

- Record every compilation request in `report.projects`, so a project that
  stops emitting analyzer tables is visible instead of silently absent.
- Enforce expected analyzers per project and target framework rather than by an
  aggregated project name.
- Remove the advertised project-only build mode; the script always builds the
  full solution so the manifest can cover every project.
- Fail closed on analyzer tables that cannot be attributed to a compilation
  request, on non-object report JSON, and on any mismatch between the expected
  and observed project/target-framework matrix.
- Record each compilation request separately so repeated project/target builds
  cannot hide one compilation without analyzers. Clear the task context on the
  compiler-server completion marker and the active table on any new request, and
  fail when a Csc task has no recognized compilation request.
- Build the report with `-m:1` so Csc TaskIds stay unique while tables are
  emitted, and test interleaved rows and sequential TaskId reuse.
- Add a failure-only diagnostic-log artifact for CI RCA.
- Reject non-finite, negative, or oversized analyzer times and budgets, measure
  build duration with a monotonic clock, fail on analyzer headers or rows that
  are not associated with a recognized total line, and record every analyzer
  assembly version when projects disagree.

## Verification

- `dotnet restore src/NovaSharp.sln --locked-mode` passed with .NET SDK
  10.0.404 (installed locally because the devcontainer only shipped 9.0).
- `./scripts/quality/analyzer-report.sh` passed end to end with the final
  single-node build: 12 analyzer assemblies, 141.7s analyzer time, 216.6s
  build, 13 projects, no unattributed sections.
- The first single-node GitHub Actions artifact measured 131.3s analyzer time
  in a 133.8s build. The committed 263000ms budget is twice that representative
  measurement.
- A deliberately contended parallel run reached 273.9s of analyzer wall time
  and exceeded an earlier provisional budget as designed; the policy documents
  that runner contention must be confirmed with an idle rerun before changing
  the budget.
- `python3 scripts/quality/test_analyzer_manifest.py` passed all 34 positive
  controls.
- `python3 scripts/quality/check_analyzer_manifest.py artifacts/analyzer-report.json`
  passed against the measured report. Fail-closed controls for a missing
  analyzer, a 999999ms budget breach, a missing report, a missing expected
  compilation/target framework, repeated compilation without analyzers, and an
  unattributed analyzer table all exited 1 with actionable messages.
- All pull request CI runs were green, including `analyzer-report`; the final
  run produced the single-node artifact used for the baseline.
- `python3 scripts/lint/check-plan-hygiene.py` passed.
- Shell syntax, executable-bit, Python-invocation, Markdown formatting/link,
  Liquid, spelling, tooling-consistency, and YAML lint checks passed.
- Full test/build/format gates are recorded in the pull request.

## Follow-ups

- Continue Wave 1 with
  [#244](https://github.com/Ambiguous-Interactive/NovaSharp/issues/244).
- [#259](https://github.com/Ambiguous-Interactive/NovaSharp/issues/259) tracks
  tightening the provisional analyzer budget from two weeks of CI measurements.
