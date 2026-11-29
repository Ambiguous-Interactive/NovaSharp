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
  timeouts in the debugger and tooling regexes, and invariant OneOf diagnostics.
  Both debugger error filters treat a timeout as unmatched and preserve any
  pause already requested by the client, so the original script error follows
  the VM's normal unwind path. The LuaPort format parser
  keeps its original behavior because Lua format strings are not .NET regex
  input; those two MA0009 suppressions are narrow and documented. The only other
  suppression is the narrowly scoped MA0150 pragma in
  `UndisposableStreamTUnitTests`, where the test verifies the default
  `object.ToString` fallback on purpose.
- Extended `scripts/quality/test_build_gates.py` with a curated-analyzer probe
  that builds one file containing a violation for each adopted rule under the
  repository's own `.editorconfig`. It asserts every rule fires, resolves the
  effective severity for real runtime and test source paths across nested
  `.editorconfig` files with EditorConfig-compatible glob semantics (including
  brace alternatives and nested-relative sections), and asserts a clean rebuild
  after the rule scope is removed.
- Extended the Lua corpus extractor to unwrap
  `string.Create(CultureInfo.InvariantCulture, ...)` and
  `FormattableString.Invariant(...)` only when the wrapper closes the first
  `DoString` argument, so a wrapped prefix of a concatenated expression is not
  extracted as the executed script. Added regex regression tests for both
  wrappers and for the concatenation case.
- Added Meziantou to the analyzer manifest and documented the curated set,
  scope decision, and positive control in the analyzer policy.

## Rule adoption record

The measurement build before fixes reported these unique diagnostics per rule.
Every hit was a true positive; no rule produced a false positive.

| Rule    | Unique hits | False positives | Resolution                                                                 |
| ------- | ----------- | --------------- | -------------------------------------------------------------------------- |
| MA0002  | 58          | 0               | Explicit `StringComparer.Ordinal` on string-keyed collections and operators |
| MA0009  | 18          | 0               | Timeouts on debugger/tooling regexes; two LuaPort parser suppressions      |
| MA0011  | 4           | 0               | `NumberStyles.Integer` plus `CultureInfo.InvariantCulture`                 |
| MA0024  | 0           | 0               | Adopted as a forward guard; probe proves it fires                          |
| MA0065  | 0           | 0               | Adopted as a forward guard; probe proves it fires                          |
| MA0066  | 0           | 0               | Adopted as a forward guard; probe proves it fires                          |
| MA0074  | 0           | 0               | Adopted as a forward guard; probe proves it fires                          |
| MA0075  | 9           | 0               | Invariant `FormattableString` or explicit invariant formatting             |
| MA0076  | 198         | 0               | `string.Create(CultureInfo.InvariantCulture, ...)` in tests and tooling    |
| MA0082  | 0           | 0               | Adopted as a forward guard; probe proves it fires                          |
| MA0150  | 1           | 0               | One narrow, justified test suppression                                     |

The issue's ~30-hit guideline exists to avoid landing a rule that leaves a
long-lived warning baseline. MA0002 and MA0076 exceeded it, but both rules were
off before this change, every hit was mechanical, and the full cleanup plus
enablement lands in this single pull request; no intermediate warning state was
committed. Splitting would have produced two stacked PRs for one atomic gate,
which the session policy prohibits.

## Verification

- `dotnet restore src/NovaSharp.sln --locked-mode` passed with .NET SDK 10.0.404.
- `dotnet build src/NovaSharp.sln -c Release --no-restore` passed with 0 warnings
  and 0 errors under the default warnings-as-errors gate, with all eleven
  curated rules at `error`.
- `./scripts/build/quick.sh` passed.
- `./scripts/test/quick.sh`: 16,357 passed, 0 failed.
- `python3 scripts/quality/test_build_gates.py`: 11 passed, including the
  curated-rule probe, nested EditorConfig resolution, and EditorConfig glob
  semantics.
- `python3 scripts/quality/test_analyzer_manifest.py`: 34 passed.
- `python3 tools/test_lua_fixture_metadata.py`: 6 passed; the corpus extractor
  found every existing fixture after the invariant-wrapped string fixes.
- `python3 tools/LuaCorpusExtractor/test_lua_corpus_extractor_v2.py`: 37 passed,
  including the wrapper and concatenation regression tests.
- `RemoteDebuggerTUnitTests` (27 tests): both error-filter timeout cases pass,
  including preservation of a pending client pause request.
- No Lua fixture covers the debugger timeout filter: `error_rx` is a host-only
  debugger command with no Lua-visible surface, so the C# regression is the
  complete coverage for that path. The Lua corpus was regenerated-checked and
  is unchanged because no Lua behavior changed.
- `./scripts/quality/analyzer-report.sh`: 15 analyzer assemblies, 47.2s analyzer
  time in a 174.3s single-node build; the manifest check passed. Meziantou itself
  measured 1.8s on the cold run; the warm total stayed well inside the 263s
  budget.
- `dotnet tool run csharpier format .` passed; Markdown formatting and link
  checks passed.
