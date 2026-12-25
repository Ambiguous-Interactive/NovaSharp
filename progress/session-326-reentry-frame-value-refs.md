# Session 326 — re-entry frame value references and cold-path outlining

Advances the synchronous CLR-to-Lua re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445), the
library callback frame work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108), and the
A1d `LuaValue` copy-site measurement in [PLAN.md](../PLAN.md). No Lua-visible
behavior, bytecode format, public facade API, or Unity payload dependency
changed.

## Backlog and CI review

- Open issues at start: 125 across cursor pages 50 + 50 + 25 + 0 (page 4
  returned zero, so pagination is exhausted). No open or draft pull requests.
  `main` CI at `c78869d9` was green for CSharpier, Benchmarks, Tests, and Pages;
  Instruction Count is schedule/manual-only and did not run for that push.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice continues the active
  Unity-style re-entry stack lane in `#445` and the hot-value reference lane in
  `#108`/A1d.

## Change

- **Execution contexts stay addressable through hot library paths.**
  `ScriptExecutionContext` is now a `readonly struct`, and internal hot helpers
  take it by `in` instead of copying the 32-byte context at every call:
  `LuaStringFormat.Format`/`AppendConversion`/`AppendStringConversion`/
  `ToFormatString`/legacy and numeric checks, `CallbackArguments.AsType`/
  `AsStringUsingMeta*`, `CallbackFunction.InvokeArgumentViewStack`,
  `CheckTableSequence`/`GetLibrarySequenceLength`/sort setup,
  `ParseGSubArguments`/`AppendValue`, and replay-path metamethod helpers.
- **Metamethod invocation stays a small frame.** `AsStringUsingMetaCore` now
  resolves plain-string metatable checks, metamethod lookup, and post-call
  completion/error handling through non-inlined helpers, and
  `LuaStringFormat.ToLegacyFormatString` keeps the Lua 5.1 conversion branch out
  of the Lua 5.2+ frame. The root format conversion still produces the same
  `__tostring` and error behavior on every version.
- **Gsub replacement callbacks leave cold table/result work outside the
  recursive frame.** `KopiLuaStringLib.AppendValue` keeps only the callback
  invocation on its active path; table lookups and post-result conversion move
  to non-inlined `AppendTableValue`/`AppendReplacementResult` helpers, with
  `in` context/replacement references through `StringGSub`.
- **Indexed sort no longer copies its table sequence into the sorter.**
  `IndexedTableSort` now holds only the comparator and optional snapshot buffer
  and carries `in TableSequence` through `Sort`/`Partition`/`Less`/`Get`/`Set`/
  `Swap`. `TableModule.Sort` creates the sequence only for the live indexed path
  (the plain-number snapshot path creates its own), and comparator validation is
  outlined to `ValidateSortComparator`. `TableSequence.Set` and sort helpers take
  `in LuaValue` values.
- **One-value facade call keeps ownership validation copy-free.** Added
  `LuaValue.ValidateAfterOwnerChecked` (`ToDynValueAfterOwnerChecked` delegates
  to it) so `LuaFunction.Call(LuaValue)` validates in place and passes the
  argument by reference into the validated call path.
- **Coverage.** Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/ValueReferenceLibraryCallbackPathsMatchAcrossDispatchModes.lua`
  and C# test `ValueReferenceLibraryCallbackPathsMatchAcrossDispatchModes`
  covering 24-element default/comparator sorts (including partitioned comparator
  calls and the plain-number snapshot), function and `__index`-backed table
  `gsub` replacements (string/number/false/nil results), and bounded/unbounded
  replacements across plain, sandbox-instrumented, and stepping-debugger
  dispatch modes.

## Unity-style re-entry stack check

Same-host `scratch/StackProbe` with tiering and PGO disabled (1 MiB thread
ceiling and Unity Mono/IL2CPP measurements remain tracked by `#294`/`#445`):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 2,464 | 1,920 | **−544 (−22.1%)** |
| `string.format('%s', self)` via `__tostring` | 2,928 | 2,416 | **−512 (−17.5%)** |
| `table.sort` comparator callback | 3,248 | 2,560 | **−688 (−21.2%)** |

The shared synchronous ceiling remains 32 (`MaxRequireDepth` 31) pending Unity
Mono/IL2CPP measurements; the existing 1 MiB bounded-thread re-entry tests pass
unchanged.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --arms
/tmp/opencode/arms-326 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-326-final --output artifacts/instruction-deltas-s326.md
--enforce`; base `c78869d9`, equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 6,844,569 | 6,844,228 | -0.005% | +0.055% | +0.915% | 0.0000% | 0.0002% | 0.026% | equal | **PASS** |
| `OneResultCall` | 10,184,761 | 10,200,441 | +0.154% | +0.157% | +0.214% | 0.0000% | 0.0031% | 0.055% | equal | **PASS** |
| `CoroutineResume` | 8,960,001 | 8,885,550 | -0.831% | -0.831% | +0.457% | 0.0000% | 0.0036% | 0.084% | equal | **IMPROVEMENT** |
| `TableGetSet` | 20,951,519 | 20,950,750 | -0.004% | -0.013% | +0.042% | 0.0000% | 0.0004% | 0.033% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed. `OneResultCall` paid
a 5-instruction-per-host-call cost for the one-value facade owner check before
the copy-free argument handoff; the deterministic gate passed and the
`CoroutineResume` path gained 0.831%.

## Validation

- Reference Lua 5.1–5.5 direct fixture runs: passed with identical expected
  output (`ValueReferenceLibraryCallbackPathsMatchAcrossDispatchModes.lua`).
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,387 passed, 0 failed, 0 skipped.
- Focused suites: `CompilerDispatchFolding` (178), `TableSort` (22),
  `TableModule` (240), `StringFormat` (108), `StringModule` (1,073),
  `StringLib` (169), `CallbackReentry` (48), `BasicModule` (313) — all passed.
- `bash scripts/packaging/build-unity-package.sh` — passed; unchanged four-DLL
  runtime payload (Unsafe, Infrastructure, Interpreter, ZString) and debugger
  assemblies.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,076
  snippets, no generated fixture diff; `python3 tools/test_lua_fixture_metadata.py`
  — 3 passed.
- VM hot-path allocation, suppression, platform testhook, test-finally,
  temp-path, TUnit version coverage (pre-existing 52-test warning), tooling
  consistency, benchmark self-tests, PLAN hygiene checks — clean.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown, audits,
  branding, namespace alignment, plan hygiene, lints, skill index, Liquid).
- Full Lua fixture comparisons (2,629 total, including the new fixture):
  - Lua 5.1 — 1,154 match / 0 mismatch / 170 both-error; ratchet passed
    (0 new/changed/missing).
  - Lua 5.2 — 953 match / 0 mismatch / 131 both-error; ratchet passed
    (0 new/changed/missing).
  - Lua 5.3 — 1,144 match / 0 mismatch / 245 both-error; ratchet passed
    (0 new/changed/missing).
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,274 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; ratchet passed with 0 new/changed/missing entries.
  - Lua 5.5 — 1,327 match / 0 mismatch / 267 both-error; ratchet passed
    (0 new/changed/missing).
- Deterministic saved-arm callgrind — all four gates passed (see table above).
- Residual: [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445)
  remains open for further synchronous re-entry reductions and Unity
  Mono/IL2CPP stack measurements; Unity execution evidence remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
