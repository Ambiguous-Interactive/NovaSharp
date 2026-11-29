# Session 234 — Curated Meziantou rules at error

## Objective

Complete [#245](https://github.com/Ambiguous-Interactive/NovaSharp/issues/245):
adopt the high-value Meziantou culture, equality, regex, and `ToString` rules at
`error` with zero violations and a positive control for the curated set.

## Carry-forward audit

- Local `main` matched `github/main` at `2076d6e3`.
- `main` CI was green at `2076d6e3` (Tests, Benchmarks, CSharpier, and pages
  builds completed successfully).
- No open pull requests were present.
- The issue inventory returned 70 open issues on the first page and 0 on the
  second, so pagination was exhausted. The gameplay-facing parity backlog
  remains #124, #125, #138, #169, #175, #176, #192, #199, #201, #207, #208,
  #212, #217, and #229. `PLAN.md` keeps the quality-platform Wave 1 as the
  current priority, so this session continued with #245 after #243 and #244.
- No GitHub connector extension was available, so repository facts came from
  local Git and the `gh` CLI.

## Changes

- Added `Meziantou.Analyzer` 3.0.342 as a central `GlobalPackageReference` and
  set `MeziantouAnalysisMode=None`, so only the curated rules are active.
- Enabled MA0002, MA0009, MA0011, MA0024, MA0065, MA0066, MA0074, MA0075,
  MA0076, MA0082, and MA0150 at `error` across the solution, including test
  projects.
- Fixed every hit: explicit ordinal string comparers in string-keyed
  collections and LINQ operators, invariant numeric parsing and formatting,
  invariant interpolation in test Lua-source and assertion text, regex match
  timeouts in the interpreter, debuggers, benchmarks, and tests, and invariant
  OneOf diagnostics. The only suppression is the narrowly scoped MA0150 pragma
  in `UndisposableStreamTUnitTests`, where the test verifies the default
  `object.ToString` fallback on purpose.
- Extended `scripts/quality/test_build_gates.py` with a curated-analyzer probe
  that builds one file containing a violation for each adopted rule, asserts
  every rule fires, then removes the rule scope and asserts a clean rebuild.
- Added Meziantou to the analyzer manifest and documented the curated set,
  scope decision, and positive control in the analyzer policy.

## Verification

- `dotnet restore src/NovaSharp.sln --locked-mode` passed with .NET SDK 10.0.404.
- `dotnet build src/NovaSharp.sln -c Release --no-restore` passed with 0 warnings
  and 0 errors under the default warnings-as-errors gate, with all eleven
  curated rules at `error`.
- `./scripts/build/quick.sh` passed.
- `./scripts/test/quick.sh`: 16,357 passed, 0 failed.
- `python3 scripts/quality/test_build_gates.py`: 9 passed, including the
  curated-rule probe that asserts every adopted Meziantou rule fires and that
  removing the rule scope produces a clean rebuild.
- `python3 scripts/quality/test_analyzer_manifest.py`: 34 passed.
- `./scripts/quality/analyzer-report.sh`: 15 analyzer assemblies, 47.2s analyzer
  time in a 174.3s single-node build; the manifest check passed. Meziantou itself
  measured 1.8s on the cold run; the warm total stayed well inside the 263s
  budget.
- `dotnet tool run csharpier format .` passed; Markdown formatting and link
  checks passed.
