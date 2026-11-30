# Session 238 — NS1001 hot-path allocation analyzer

## Objective

Complete [#246](https://github.com/Ambiguous-Interactive/NovaSharp/issues/246):
ship the internal NovaSharp analyzer package with `NS1001`, its positive
controls, release tracking, and a documented replacement for the regex
hot-path allocation lint.

## Carry-forward audit

- Local `main` matched `github/main` at `f9e9cdd7`.
- `main` CI was green at `f9e9cdd7` (Tests, Benchmarks, CSharpier, and pages
  builds all completed successfully).
- No open pull requests were present.
- The issue inventory returned 69 open issues on the first page and an empty
  second page, so pagination was exhausted. The gameplay-facing parity backlog
  remains #124, #125, #138, #169, #175, #176, #192, #199, #201, #207, #208,
  #212, #217, #229, #235, and #266. `PLAN.md` keeps the quality-platform Wave 1
  as the current priority, so this session continued with the last analyzer
  foundation item, #246.

## Changes

- Added `src/analyzers/WallstopStudios.NovaSharp.Analyzers`, a `netstandard2.0`
  internal-only analyzer project. It uses `EnforceExtendedAnalyzerRules`, ships
  `AnalyzerReleases.Shipped.md` and `AnalyzerReleases.Unshipped.md`, and leaves
  `RS2008` enabled.
- Implemented `NS1001` with `IOperation` analysis. It reports `LuaValue` array
  creation (explicit, implicit, target-typed initializer), `List<LuaValue>`
  construction, and `ScriptExecutionContext` construction when the file is
  `DataTypes/CallbackFunction.cs`, `Execution/ScriptExecutionContext.cs`, or
  under `Execution/VM/`. The scope mirrors the removed regex lint, and generated
  code is excluded.
- The semantic analysis found two `LuaValue` array initializers in
  `Processor.ToTuple` that the regex lint missed. All 17 current allocation
  sites are covered by 9 method-scoped `[SuppressMessage]` attributes and 3
  line-scoped `#pragma warning disable NS1001` regions in the largest hot
  methods; every suppression carries the original A5 reason.
- Wired the analyzer into the interpreter build as an analyzer-only project
  reference and into the existing TUnit test project as a normal reference.
  `HotPathAllocationAnalyzerTUnitTests` has 12 controls covering every tracked
  allocation kind, the callback/context file scopes, implicit and target-typed
  arrays, cold paths, unrelated types, similar paths outside the runtime root,
  `[SuppressMessage]`, and `#pragma` suppressions.
- Removed `scripts/lint/check-vm-hotpath-allocations.py`, its CI wrapper, the
  pre-commit hook, and the related README entries. The analyzer is now the
  build-time gate; no allowlist is duplicated.
- Added `NS1001` at `error` in `.editorconfig`, registered the analyzer and its
  compilation in `docs/quality/analyzer-manifest.json`, documented the rule and
  controls in `docs/quality/analyzer-policy.md`, and added the cold measurement
  to `docs/quality/analyzer-baseline.json`.
- Removed completed #246 from the quality-platform Wave 1 list in `PLAN.md`.

## Verification

- `dotnet build src/runtime/.../WallstopStudios.NovaSharp.Interpreter.csproj -c Release -t:Rebuild`:
  succeeded with zero `NS1001` diagnostics after suppression.
- `./scripts/test/quick.sh -c HotPathAllocationAnalyzer --no-build`: 12 passed.
- `./scripts/quality/analyzer-report.sh`: 16 analyzers, 75163ms of 259759ms
  (28.9% share) on a cold single-node build; `check_analyzer_manifest.py`
  passed after adding the analyzer project and assembly to the manifest.
- `python3 scripts/quality/test_analyzer_manifest.py`: 34 passed.
- `python3 scripts/lint/check-suppressions.py` and
  `python3 scripts/lint/test_check_suppressions.py`: passed (72 tests).
- `dotnet tool run csharpier check .`: 859 files checked, no changes.
- `./scripts/build/quick.sh --all`: succeeded with 0 warnings and 0 errors.
- `./scripts/test/quick.sh`: 16376 passed, 0 failed.
- `python3 tools/SpellingAudit/spelling_audit.py`,
  `python3 tools/NamingAudit/naming_audit.py ... --verify-log`, the refreshed
  documentation audit log, and `python3 scripts/lint/check-plan-hygiene.py`
  passed.

## Follow-ups

- `NS1002` Lua version gating, `NS1003` deterministic time/random, and `NS1004`
  test scope hygiene remain from the #246 follow-up list; they are tracked in
  [#271](https://github.com/Ambiguous-Interactive/NovaSharp/issues/271).
- The A5 suppressions are deliberate debt. Remove each one with the
  corresponding call-layout or callback-context work in
  [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) and
  [#240](https://github.com/Ambiguous-Interactive/NovaSharp/issues/240).
