# Session 313 — table fast-path reference semantics

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the hot table/named-index helper work tracked by
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 124 across two GraphQL cursor pages (100 + 24; the final
  page reported `hasNextPage: false`, matching `totalCount: 124`). No open or
  draft pull requests. `main` CI at `1ccc081a` was green for Tests, Benchmarks,
  CSharpier, and Pages.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#322` backward-goto close ordering, `#365`–`#381` io/string edge
  cases) and the blocked Unity Mono/IL2CPP execution evidence in `#294`. This
  slice takes the active A5 table/named-index slow-path work named in `PLAN.md`.

## Change

- **Table writes report NaN without integer conversions.** `LuaValue.IsNaNNumber`
  checks the float subtype and raw bits directly, and `IsNilOrNan` delegates to
  it. `TableStorage.TrySetIntExistingNonNil` updates the array entry by
  reference and uses the subtype check; its hash fallback reuses the same check.
- **Integer and named table reads write destinations in place.** `ExecIndexBasic`
  passes the base stack slot to `Table.TryRawGetNonNilInt` instead of copying
  through a local and `Set`; `ExecIndexBasicNamed`/`ExecIndexNamed` use
  `TryRawGetNonNilStringHashedInto` to write the stack slot directly and fall
  back to `GetValue` for `__index`/stale-hash handling. The lookup helpers only
  write on a non-nil hit, leaving the original base slot for slow paths.
- **Integer table writes pass the stack value by reference.** `ExecIndexSetBasic`
  handles the common scalar `NumVal2 == 0` case directly from the value stack
  slot and falls through to `ExecIndexSetBasicFallback` only for tuple/void or
  multi-value assignments. `Table.TrySetExistingIntegerValue` and
  `TableStorage.TrySetIntExistingNonNil` accept `in LuaValue`, avoiding
  intermediate struct copies while preserving ownership checks and fallback
  semantics.
- **Named string lookup avoids redundant work.** `FindStringHashed` rejects
  negative hashes once, checks the node hash directly, and reads the node key by
  reference; `ClosureContext.ValidateIndex` inlines into upvalue loads;
  `ExecBeginFn` assigns `LocalScope` only when the retained scope is replaced.
- Added the hand-authored all-version fixture
  `LuaFixtures/CompilerDispatchFoldingTUnitTests/TableFastPathRefSemanticsMatchAcrossDispatchModes.lua`
  and C# test covering named/string reads, missing/present-nil entries,
  `__index`/`__newindex` fallbacks, integer updates including nil/non-number
  values, NaN length-cache invalidation, and table-valued string/integer-key
  writes across plain, sandbox-instrumented, and stepping-debugger dispatch
  loops.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests,
base `1ccc081a`, artifact `artifacts/instruction-deltas-s313.md`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 7,927,115 | 7,927,030 | −0.001% | +0.042% | +0.222% | equal | **PASS** |
| `OneResultCall` | 12,305,846 | 12,133,915 | **−1.397%** | −1.409% | −0.452% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 11,434,212 | 11,176,208 | **−2.256%** | −2.245% | +0.376% | equal | **IMPROVEMENT** |
| `TableGetSet` | 24,268,145 | 23,513,820 | **−3.108%** | −3.109% | −0.330% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed with 0.0000% baseline spread.
A rejected experiment kept the hot path/build cost bounded:
`[MethodImpl(AggressiveInlining)]` on `TableStorage.FindStringHashed` reduced
quiet counts further but raised `libclrjit.so` startup compilation cost by
~53–59M native instructions across scenarios, failing the native gate; removing
the attribute kept the quiet wins while passing every native gate.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,263 passed, 0 failed, 0 skipped.
- `./scripts/test/quick.sh --full -c CompilerDispatchFolding` — 105 passed.
- Lua 5.1–5.5 reference fixture comparison after the fixture addition:
  - Lua 5.1 — 1,141 match / 0 mismatch / 170 both-error.
  - Lua 5.2 — 940 match / 0 mismatch / 131 both-error.
  - Lua 5.3 — 1,131 match / 0 mismatch / 245 both-error.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,261 match / 2 known devcontainer
    reference artifacts / 255 both-error (`TableLibraryIndexedAccessTUnitTests.OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests.GenericForClosingValueFollowsLexicalExitOrder`).
  - Lua 5.5 — 1,314 match / 0 mismatch / 267 both-error.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074 snippets
  (438 NovaSharp-only, 1,636 comparable); `python3 tools/test_lua_fixture_metadata.py`
  — 3 passed.
- `python3 tools/lua_error_ratchet.py` against the five comparison reports — 0
  new, 0 changed, 0 missing.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  four-DLL runtime payload (Unsafe, Infrastructure, Interpreter, ZString).
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `check-plan-hygiene.py`, `check-suppressions.py`, naming/namespace/spelling/
  branding audits, and `python3 scripts/benchmarks/instruction-deltas.py --self-test`
  — clean.

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for `ExecForLoop`/`ExecArgs`/`InternalExecCall` frame probes and
  flat-fetch/opcode-switch probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP synchronous re-entry stack measurements.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
