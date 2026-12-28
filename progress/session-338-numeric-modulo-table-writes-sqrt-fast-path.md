# Session 338 — float modulo/floor-division, integer table-insert, and sqrt fast paths

Advances the Phase A5/A4.5 call-path and arithmetic work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) while
preserving exact Lua 5.1–5.5 behavior and the netstandard2.1/Unity package
constraints.

## Change

- **Float modulo and floor-division fast paths.** `LuaNumber` now owns a shared
  `ModuloDouble`/`FloorDivideDouble` implementation, and both the literal and
  binary `%`/`//` VM handlers evaluate number operands directly instead of
  routing through the argument-pushing slow path, nullable number wrappers, and
  version dispatch. The shared remainder preserves the Lua 5.1/5.2 float-only
  `a - floor(a/b)*b` rule, the Lua 5.3 sign-product rule, and the Lua 5.4+
  sign-comparison rule. String coercion, metamethod, integer divide-by-zero,
  and debug/instrumented dispatch paths stay on their existing slow handlers.
- **Metatable-safe integer table-insert fast path.** `Table.SetIntegerValue`
  shares the raw positive-integer write path with `Table.Set(int)`. The VM
  `ExecIndexSetBasic` handler now writes missing positive-integer keys directly
  when the target table has no metatable, while keeping the existing
  `__newindex` resolution for every table with a metatable. Ownership checks,
  nil removal/reinsert, cached-length invalidation, mutation versions, iterator
  bookkeeping, and sandbox allocation tracking remain intact.
- **Fast builtin sqrt dispatch.** `FastBuiltinKind` and module registration now
  also mark `math.sqrt`, letting the plain/tail VM fast-builtin path compute
  numeric one-argument square roots without renting a CLR call frame or
  constructing an argument view. Non-number arguments, arities other than one,
  debugger-attached calls, foreign callbacks, and overridden module entries fall
  back to the normal callback path; result subtype remains float.

## Measurements

### Callgrind probe: TableMutation

`/tmp/opencode/TableMutationProbe`, Lua 5.4, 800 runs, tiering/PGO off,
baseline `109658b5` vs candidate (output digest equal):

| Metric | Baseline | Candidate | Delta |
| --- | ---: | ---: | ---: |
| NovaSharp method self instructions | 309,651,247 | 236,729,436 | **−23.55%** |
| Process instructions | 1,637,620,019 | 1,521,481,148 | **−7.09%** |

The removed slow chains were `ExecModSlow` 21.0M, `CastToLuaNumber` 13.3M,
`LuaNumber.Modulo` 6.3M, `ExecBinaryLiteralModSlow` 5.9M, `ExecIndexSetBasicSlow`
17.3M, `ExecIndexSetSlow` 9.0M, `Table.SetValue` 8.0M, and `Table.Set` 7.1M
baseline self instructions; the replacement literal modulo handler runs at
9.6M and `Table.SetIntegerValue` at 6.3M for the same 800-run workload.

### Paired pinned CPU probes

`scratch/CpuProbe`, Lua 5.4, `taskset -c 2,3`, `PROBE_WARM=0.6`, four 0.3s
rounds per arm, two alternating A/B pairs (best of four per arm):

| Scenario | Baseline A | Candidate B | Delta |
| --- | ---: | ---: | ---: |
| `TableMutation` | 29.7 / 29.7 us | 24.1 / 23.8 us | **−18.9% / −19.9%** |
| `CoroutinePingPong` | 65.8 / 65.3 us | 62.1 / 61.7 us | **−5.6% / −5.5%** |
| `NBody` | 1,103.8 / 1,108.0 us | 1,057.2 / 1,017.2 us | **−4.2% / −8.2%** |
| `SpectralNorm` | 5,639.3 / 5,652.6 us | 5,613.5 / 5,568.6 us | **−0.5% / −1.5%** |
| `TableIntFillIter` | 214.4 / 216.9 us | 215.3 / 211.8 us | +0.4% / −2.4% |

Same-run NLua context for the candidate: `TableMutation` 24.3 vs 6.7 us,
`CoroutinePingPong` 65.0 vs 43.4 us, `NBody` 1,036.1 vs 284.8 us,
`SpectralNorm` 5,696.6 vs 1,896.3 us (this host's ambient noise puts
`TableMutation` at about 3.6x NLua, down from about 4.2x on the saved baseline).

### Deterministic instruction-count gate

`artifacts/instruction-deltas-s338.md` (baseline `109658b5`, four baseline runs
plus one candidate profile per scenario, output digests equal):

| Scenario | Baseline median | Candidate median | Delta | Gate |
| --- | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,610,885 | 6,611,160 | +0.004% | **PASS** |
| `OneResultCall` | 9,243,339 | 9,243,489 | +0.002% | **PASS** |
| `CoroutineResume` | 8,229,881 | 8,230,031 | +0.002% | **PASS** |
| `TableGetSet` | 19,944,732 | 19,996,594 | +0.260% | **PASS** |

## Validation

- `./scripts/build/quick.sh` — 0 warnings, 0 errors.
- `dotnet build src/NovaSharp.sln -c Release -nologo` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,473 passed, 0 failed, 0 skipped.
- Focused: `CompilerDispatchFolding` (238), `TableTUnitTests` (661),
  `TableStorage` (81), `LuaNumber` (89), `IntegerFastPath` (5),
  `MathModule` (694), `AllocationBaseline` (8) — passed.
- New/extended Lua fixtures verified under reference `lua5.1`–`lua5.5`.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — regenerated
  (2,079 snippets; manifest unchanged).
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- Local Lua comparison corpus: 5.1 (1,169 match / 0 mismatch), 5.2 (968 / 0),
  5.3 (1,159 / 0), and 5.5 (1,343 / 0) enforced clean; 5.4 local reference
  shows only the two pre-existing devcontainer artifacts
  (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`
  and
  `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`),
  with PR CI 5.4 green.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean (9 allowlisted
  patterns).
- `python3 scripts/lint/check-suppressions.py` — clean (199 suppressions).
- `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL runtime
  payload unchanged.
- `python3 scripts/benchmarks/instruction-deltas.py --arms
  /tmp/opencode/arms-338-final --runs 4 --candidate-runs 1 --enforce` — all
  four scenarios PASS.
- `bash ./scripts/dev/pre-commit.sh` — passed.

## Review hardening

- Added direct `ModLiteral`/`FloorDivLiteral` nonzero integer, float, and mixed
  operand assertions so both literal superinstruction fast paths are exercised
  outside the integer divide-by-zero branches.
- Added dynamic integer-key metatable `__newindex` fallback and no-metatable
  insert/delete/reinsert length assertions to cover the new
  `ExecIndexSetBasic` direct-write branch.
- Added `math.sqrt` missing/invalid/colon-call and tail-call fallback coverage
  across plain, instrumented, and debugger dispatch modes.

## Residual

- Unity Mono/IL2CPP runtime measurements remain blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
- Remaining A5/A4.5 levers: safe global-import caching, further
  call-frame/dispatch trimming, and integer/for-loop table-read tuning for the
  table-heavy benchmarks.
