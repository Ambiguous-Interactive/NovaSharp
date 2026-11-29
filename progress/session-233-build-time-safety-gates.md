# Session 233 — Build-time API and package safety gates

## Objective

Complete [#244](https://github.com/Ambiguous-Interactive/NovaSharp/issues/244):
adopt central package management, NuGet audit, banned APIs, and public API
tracking, with a positive control for each gate.

## Carry-forward audit

- Local `main` matched `github/main` at `1df5d16a`.
- `main` had 30 completed checks and all were success, skipped, or neutral.
- No open pull requests were present.
- The issue inventory returned 70 open issues on one page; pagination was
  exhausted because the result count was below the requested 100.
- The gameplay-facing parity backlog remains #124, #125, #138, #169, #175,
  #176, #192, #199, #201, #207, #208, #212, #217, and #229. `PLAN.md` keeps the
  quality-platform Wave 1 as the current priority, so this session continued
  #244 as the next falsifiable slice.
- No GitHub connector extension was available in the session, so repository
  facts came from local Git and the `gh` CLI.
- Previous session 232 left #244 as the next Wave 1 task.

## Changes

- Added `Directory.Packages.props` and enabled central package management.
  Removed every `Version` attribute from `PackageReference` items and regenerated
  all lock files. SourceLink moved to `10.0.404`, which removes the vulnerable
  `Microsoft.Build.Tasks.Git` 8.0.0 transitive dependency.
- Enabled `NuGetAudit` with `NuGetAuditMode=all` and `NuGetAuditLevel=low`.
  Audit warnings stay warnings on pull-request restore; the weekly
  `NuGet audit` workflow and `scripts/quality/nuget-audit.sh` are the blocking
  gate.
- Added `Microsoft.CodeAnalysis.BannedApiAnalyzers` with per-project files:
  runtime time/random and enum `ToString()` bans, plus test `Path.GetTempPath`.
  Fixed the enum hot paths with the existing `EnumStringCache` helpers, suppressed
  only the provider adapter and undefined-value fallbacks, and documented every
  suppression.
- Added `Microsoft.CodeAnalysis.PublicApiAnalyzers` to the interpreter. Generated
  the complete `PublicAPI.Shipped.txt` surface (2,648 symbols) from the
  analyzer's own RS0016 API-name payload, added `PublicAPI.Unshipped.txt`, and
  moved the existing facade-only reflection contract to
  `NovaSharpFacade.PublicAPI.txt`.
- Added `scripts/quality/check_nuget_audit.py`, `nuget-audit.sh`,
  `test_nuget_audit.py`, and `test_build_gates.py`. The controls prove central
  versions are required, a banned call fails and a justified suppression passes,
  a public API addition is reported until declared, and a removed symbol is
  reported when its shipped line remains. The audit pins and requires the
  official NuGet vulnerability source, fails on report problems, and fails
  closed when the list command cannot run.
- Added the weekly `.github/workflows/nuget-audit.yml` workflow and wired the
  offline positive controls into the `analyzer-report` pull-request job; the
  network-dependent audit fixture runs only in the scheduled lane.
- Added `LuaBatchRunner` to the solution so its lock file, build, analyzers, and
  vulnerability graph are covered by the same gates as every other project.
- Documented the gates in `docs/quality/build-gates.md`, linked the policy and
  indexes, updated the analyzer manifest with both new analyzer assemblies, and
  refreshed the analyzer baseline with a post-gate measurement.
- Removed completed #244 from `PLAN.md`; follow-up for the four disabled
  API-shape/nullable rules is tracked in
  [#261](https://github.com/Ambiguous-Interactive/NovaSharp/issues/261).

## Review fixes

- Shared the test banned-symbols file from `src/tests/TestInfrastructure` and
  wired it into both TUnit test projects so remote debugger tests cannot bypass
  the temp-file scope rule.
- Reverted cold error and fallback paths to direct `ToString()` under narrow
  `RS0030` suppressions instead of populating the process-wide enum cache with
  arbitrary invalid values; this covers `Script.SetTypeMetatable`, `DataType`,
  `IoModule`, `LuaCompatibilityProfile`, and the coroutine-state fallback.
- Replaced the file-wide suppressions in `SystemRandomProvider` and
  `TempResourcesScopes` with class-scoped or method-scoped suppressions.
- Made the NuGet audit fail closed: it pins the official vulnerability source,
  rejects reports without that source, rejects `problems`, requires the
  `--vulnerable` report shape, and prints the list command diagnostics on
  failure.
- Added `NU1900` to the warnings-not-errors set so a vulnerability-feed outage
  cannot fail an unrelated pull-request restore.
- Added `LuaBatchRunner` to the solution, regenerated its v2 lock file, and
  extended the analyzer manifest so it participates in restore, build, analyzer,
  and audit gates.
- Made the PR audit step offline-only and kept the network-dependent fixture in
  the scheduled workflow.
- Added `DateTimeOffset.Now`/`UtcNow` bans, suppressed only in the production
  `SystemTimeProvider` adapter, and extended the banned-API positive control to
  probe `DateTimeOffset.UtcNow`, `System.Random`, and `System.Enum.ToString()`.
- Added `EnumStringCacheTUnitTests` for every cache-backed name path touched by
  the banned-API cleanup, including the unknown-value fallback, plus a C# test
  and Lua fixture proving the stdio handles remain distinct.
- Refreshed the analyzer baseline block to the current 14-analyzer measurement.
- Added lock-schema, NU1008, source-infrastructure wiring, and no-audit-source
  controls.
- Disabled NuGet audit in the synthetic probe projects so a feed outage or a new
  advisory cannot fail an unrelated pull-request probe build.
- Kept cached enum names only for defined `PerformanceCounter` and
  `StandardFileType` values; invalid values use direct `ToString()` without
  retention.
- Required `--include-transitive` in the audit report parameters, rejected
  listed packages with missing or empty vulnerability details, and banned
  `Path.GetTempFileName` in test projects.

## Verification

- `dotnet restore src/NovaSharp.sln --locked-mode` passed.
- `dotnet build src/NovaSharp.sln -c Release --no-restore` passed with 0
  warnings and 0 errors under both SDK 10.0.404 (local) and SDK 10.0.100 (the
  version CI installs from `global.json`).
- A temporary project inside the repository referencing vulnerable
  `Newtonsoft.Json` 12.0.1 restored successfully with only an `NU1903` warning,
  proving advisories do not fail unrelated pull-request restores; the audit
  script fails on the same fixture.
- `./scripts/quality/analyzer-report.sh`: 14 analyzer assemblies, 38.6s
  analyzer time, 155.6s build, 14 project/target compilations, manifest and
  263s budget passed.
- `python3 scripts/quality/test_analyzer_manifest.py`: 34 passed.
- `python3 scripts/quality/test_build_gates.py`: 7 passed, including the
  wiring checks, all banned-API probes, NU1008, lock schema, and public-API
  add/remove controls.
- `EnumStringCacheTUnitTests`: 2 passed.
- `IoStdHandleUserDataTUnitTests`: 80 passed, including the new stdio-handle
  distinctness case across all Lua versions.
- `python3 tools/test_lua_fixture_metadata.py`: 6 passed after regenerating the
  fixture manifest with `tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py`
  (2,117 snippets).
- A temporary `DateTime.Now` probe added to the interpreter failed the real
  build with `RS0030`; a temporary public type failed with `RS0016`; removing
  each probe returned the build to green.
- `python3 scripts/quality/test_nuget_audit.py`: 12 passed locally; the
  pull-request lane runs the 11 offline parser/script controls and the scheduled
  lane adds the vulnerable `Newtonsoft.Json` 12.0.1 fixture.
- `./scripts/test/quick.sh --no-build -c NovaSharpFacadeSmokeTUnitTests`: 55
  passed, including the facade baseline check from its new file.
- Full solution build, full test suite, formatting, lint, and pre-commit gates
  are recorded in the pull request.
