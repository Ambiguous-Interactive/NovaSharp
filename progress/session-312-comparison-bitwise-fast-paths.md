# Session 312 — comparison and bitwise fast paths

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the remaining comparison/bitwise scope in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) with
deterministic instruction-count evidence. No Lua-visible behavior, bytecode
format, public facade API, or Unity payload dependency changed.

## Backlog and CI review

- Open issues at start: 124 across two cursor pages (100 + 24; the final page
  reported `pageInfo.hasNextPage: false`, matching `totalCount: 124`). No open
  or draft pull requests. `main` CI at `a96d06af` was green for Tests,
  Benchmarks, CSharpier, and Pages.
- Highest gameplay-impact open issues remain the semantic divergences (#415 weak
  tables, #322 backward-goto close ordering, #365–#381 io/string edge cases)
  and the blocked Unity Mono/IL2CPP execution evidence in #294. This slice takes
  the active A5 comparison/bitwise slow-path work named in `PLAN.md`.

## Change

- **Comparison hot paths use the cached numeric profile.** `ExecLess`,
  `ExecLessEq`, and `ScriptExecutionContext.CompareLibraryLessThan` pass
  `ScriptOptions.IsFloatOnlyArithmetic` into
  `TryCompareBuiltInLessThan`/`TryCompareBuiltInLessThanOrEqual`, removing the
  per-comparison `LuaVersionDefaults.Resolve` and float-only profile test.
  Integer comparisons read the subtype payload directly; float/profile
  comparisons use `LuaValue.Number` or `LuaNumber.LessThan`/`LessThanOrEqual`
  without another version lookup. The cached flag already updates whenever
  `CompatibilityVersion` changes.
- **Bitwise fast paths avoid wrapper and delegate work.** `ExecBitAnd`,
  `ExecBitOr`, `ExecBitXor`, `ExecShiftLeft`, `ExecShiftRight`, and `ExecBitNot`
  now share `TryGetBitwiseInteger`, which reads `LuaNumber` payloads directly
  and only parses strings under Lua 5.3. The inlined `ExecBitwiseBinary` switch
  applies the operator without invoking the `Func<long, long, long>` slow-path
  delegate; slow metamethod/error paths keep the existing delegate and stack
  consumption.
- Added the hand-authored all-version fixture
  `CompilerDispatchFoldingTUnitTests/ComparisonAndBitwiseFastPathsMatchAcrossDispatchModes.lua`
  and C# test covering string/numeric ordering, NaN, integer/float boundaries,
  ordering metamethod fallbacks, Lua 5.3+ bitwise results and float conversion,
  Lua 5.3 string coercion versus 5.4/5.5 rejection, and bitwise metamethod
  fallbacks across plain, sandbox-instrumented, and stepping-debugger dispatch
  loops. Added `ScriptOptionsTUnitTests.ChangingCompatibilityVersionUpdatesComparisonProfile`
  to pin the cached flag on the comparison path.

## Rejected experiment

Replacing the delegate parameter and inline switch with a shared
`ApplyBitwiseOperation` helper shrank the bitwise wrappers enough for tiered-off
JIT to inline them into `RunPlainDispatchLoop`. That spilled the dispatch loop's
ordinary `FastStack`/`ExecStoreLcl` inlining and regressed the comparison/bitwise
probe from −6.566% to +15.184%; the measured delegate-plus-switch shape was
restored.

## Deterministic instruction counts

Comparison/bitwise probe (Lua 5.4, 64 calls of a 4,096-iteration loop with
`<`, `<=`, `>`, `>=`, `&`, `|`, `~`, `<<`, `>>`; saved-arm callgrind, four
baseline runs and one candidate run, identical output, base `a96d06af`):

| Metric | Baseline | Candidate | Delta |
| --- | ---: | ---: | ---: |
| Probe quiet instructions | 1,557,163,229 | 1,454,927,064 | **−6.566%** |
| Comparison method self instructions | 132,055,040 | 123,002,880 | **−6.856%** |
| Bitwise method self instructions | 254,525,565 | 161,341,560 | **−36.610%** |

Saved-arm callgrind run of the four standard scenarios
(`python3 scripts/benchmarks/instruction-deltas.py --arms /tmp/opencode/ic-arms-s312 --work-dir /tmp/opencode/ic-profiles-s312-final2 --output artifacts/instruction-deltas-s312.md --runs 4 --candidate-runs 1 --enforce`,
base `a96d06af`) confirms the touched paths add no cost to the existing hot
scenarios:

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 7,927,561 | 7,927,561 | +0.000% | −0.019% | +0.208% | equal | **PASS** |
| `OneResultCall` | 12,308,059 | 12,308,167 | +0.001% | +0.022% | +0.251% | equal | **PASS** |
| `CoroutineResume` | 11,434,429 | 11,434,429 | +0.000% | +0.009% | +0.015% | equal | **PASS** |
| `TableGetSet` | 24,267,410 | 24,267,410 | +0.000% | −0.008% | −0.390% | equal | **PASS** |

All four scenarios passed the quiet, total, native, and output-digest gates.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,258 passed, 0 failed, 0 skipped.
- Lua 5.1–5.5 reference outputs match the new fixture exactly, including the
  Lua 5.3 string-coercion and Lua 5.4/5.5 rejection split.
- Full Lua fixture comparison after the fixture addition (2,612 total
  fixtures/snippets):
  - Lua 5.1 — 1,140 match / 0 mismatch / 170 both-error; enforce passed.
  - Lua 5.2 — 939 match / 0 mismatch / 131 both-error; enforce passed.
  - Lua 5.3 — 1,130 match / 0 mismatch / 245 both-error; enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,260 match / 255 both-error; the two
    reported mismatches are the known devcontainer reference artifacts
    (`TableLibraryIndexedAccessTUnitTests.OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests.GenericForClosingValueFollowsLexicalExitOrder`).
  - Lua 5.5 — 1,313 match / 0 mismatch / 267 both-error; enforce passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074
  snippets (438 NovaSharp-only, 1,636 comparable); `python3
  tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  four-DLL runtime payload (Unsafe, Infrastructure, Interpreter, ZString).
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `bash ./scripts/dev/pre-commit.sh` — passed.

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for `ExecForLoop`/`ExecArgs`/`InternalExecCall` frame probes and
  flat-fetch/opcode-switch probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP synchronous re-entry stack measurements.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
