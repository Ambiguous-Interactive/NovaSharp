# Session 339 — named-field node cache, direct `LuaValue` copies, and fused local stores

Advances the Phase A5/A4.5 table-field, value-copy, and call-path work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) and the
CLR-to-Lua boundary path, while preserving exact Lua 5.1–5.5 behavior and the
netstandard2.1/Unity package constraints.

## Backlog and CI review

- Open issues: 125 across two API pages (100 + 25, final page below the 100
  page size, pagination exhausted). Highest gameplay-impact issues remain the
  semantic divergences (`#415` weak tables, `#365`–`#381` io/string edge cases)
  and the blocked Unity Mono/IL2CPP execution evidence (`#294`). No open or
  draft pull requests.
- Main CI at `13fa536a`: Tests, Benchmarks, CSharpier, NuGet audit, and Pages
  were green. The scheduled `Instruction Count` run `52254720250` failed the
  native gate against the durable `instruction-count-baseline` branch
  (`28ff2dc4`): four merged perf PRs accumulated +1.6–2.2% `libclrjit`
  compilation instructions while managed hot instructions decreased by
  1.4–3.8%. Each PR had passed its own immediate-parent gate, but the accepted
  baseline only advanced after a passing scheduled run, deadlocking the stale
  baseline.
- Recovery: refreshed the accepted baseline branch to the latest accepted main
  commit and added an audited manual-dispatch path
  (`accept_baseline: true` with an explicit reviewed `baseline_ref`) to
  `.github/workflows/instruction-count.yml`, documented in
  `scripts/benchmarks/README.md` and `docs/performance/noise-floor.md`. The
  scheduled regression gate is unchanged.

## Change

- **Node-based named-field cache.** `NamedIndexCache` now stores a monotonic
  table identity, the table's new `StructureVersion`, the instruction literal
  tag, and a live hash-node index. Reads and existing-entry writes resolve the
  node once and read the live value from `TableStorage`, so value updates stay
  visible without invalidation, cache entries retain no tables or values, and
  cache hits avoid weak-reference callback and string-hash lookups. Structural
  changes (clear, remove, rehash/resize) bump `StructureVersion`; value writes
  do not. `Table`/`TableStorage` gained internal cached-node read/write helpers
  preserving ownership checks, mutation versions, length caches, nil-entry
  bookkeeping, and allocation tracking. The legacy weak-reference/value cache
  and `TryGetNonNilStringHashedInto`/`TryRawGetNonNilStringHashedInto` helpers
  were removed. Fast named-write dispatch uses the same cache for `IndexSetN`
  and literal-string `IndexSet`.
- **Direct `LuaValue` field copies.** `LuaValue` uses an explicit sequential
  layout mirrored by a private mutable layout and `CopyTo(ref LuaValue)` copies
  the scalar/type fields directly, deferring the GC write barrier to the
  reference field only when present. The public struct remains 24 bytes on
  64-bit targets. `ValueSlot`, `UpvalueCell`, local/literal/upvalue loads, and
  CLR-to-Lua argument pushes use the direct copy instead of the 24-byte
  GC-aware struct-assignment helper. `System.Runtime.CompilerServices.Unsafe`
  is now a direct runtime package reference (already shipped in the four-DLL
  UPM payload for ZString) and the dependency-surface allow-list is explicit.
- **Redundant scalar and store-pop folding.** Parenthesized expressions emit
  `Scalar` only when the operand is actually multi-value (`FunctionCall`,
  varargs, or another scalar-producing adjustment), preserving `(...)`
  multi-value truncation. Single-target mutable local assignments emit the new
  `StoreLclPop` opcode (value `77`), which stores the selected value and drops
  its source slot in one dispatch; chunk read/write validation, field metadata,
  opcode names, both dispatch loops, and tests cover it. Bytecode format
  compatibility for existing chunks is unchanged.
- **Host-entry argument copies.** CLR-to-Lua frame entry and the two-scalar host
  argument fast path copy values with `CopyTo` into reserved stack slots
  without intermediate struct copies.

## Measurements

Deterministic saved-arm callgrind gates (`artifacts/instruction-deltas-s339.md`,
base `13fa536a`, four baseline runs plus one candidate profile per scenario,
equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Null-arm spread | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,611,052 | 6,478,988 | −1.998% | −2.000% | +0.236% | 0.0016% | **IMPROVEMENT** |
| `OneResultCall` | 9,242,971 | 9,185,337 | −0.624% | −0.615% | +0.988% | 0.0000% | **IMPROVEMENT** |
| `CoroutineResume` | 8,228,220 | 8,051,912 | −2.143% | −2.142% | +0.795% | 0.0015% | **IMPROVEMENT** |
| `TableGetSet` | 19,995,847 | 19,719,167 | −1.384% | −1.395% | −0.083% | 0.0005% | **IMPROVEMENT** |

Callgrind JIT method self-instruction sums on the comparison probes (baseline
`13fa536a` vs candidate, output digests equal):

| Scenario | Baseline JIT self Ir | Candidate JIT self Ir | Delta | Process Ir delta |
| --- | ---: | ---: | ---: | ---: |
| `NBody` (2 runs) | 40,228,220 | 29,558,940 | **−26.52%** | −1.10% (1,598,818,593 → 1,581,248,628) |
| `SpectralNorm` (1 run) | 112,650,079 | 108,154,446 | **−3.99%** | −0.17% (1,602,443,131 → 1,599,682,935) |

Same-run pinned `CpuProbe` A/B (`taskset -c 2,3`, process CPU time, alternating
A/B/B/A, baseline `13fa536a` vs candidate):

| Scenario | Baseline best | Candidate best | Delta | Candidate vs NLua |
| --- | ---: | ---: | ---: | ---: |
| `NBody` | 1,198.7 / 1,318.2 us | 800.0 / 811.8 us | **−33.3% / −38.4%** | 2.2–2.4x (baseline 3.1–3.3x) |
| `SpectralNorm` | 6,188.5 / 6,626.7 us | 5,681.9 / 5,629.0 us | **−8.2% / −15.1%** | 2.2–2.5x (baseline 2.7–2.8x) |

Host ambient load was elevated during the wall probe; the deterministic
callgrind gate and JIT method sums above are the regression evidence.

## Validation

- `./scripts/build/quick.sh` — 0 warnings, 0 errors.
- `dotnet build src/NovaSharp.sln -c Release -nologo` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,494 passed, 0 failed, 0 skipped.
- Focused: `CompilerDispatchFolding`, `ByteCodeTUnitTests`,
  `ProcessorBinaryDump`, `LuaValueTUnitTests`, `TableStorage`, `TableTUnitTests`,
  `NamedIndexCache`, `DeferredValueStackClear`, `RuntimeDependencySurface`,
  `InstructionFieldUsageExtensions`, `AdjustmentExpression` — passed.
- New fixture `ParenthesizedScalarAndLocalStore.lua` verified directly under
  reference `lua5.1`–`lua5.5` (`ok`).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — regenerated
  (2,079 snippets, unchanged manifest); `python3 tools/test_lua_fixture_metadata.py`
  — 3 passed.
- Lua comparison corpus: 5.1 (1,170 match / 0 mismatch / 170 both-error),
  5.2 (969 / 0 / 131), 5.3 (1,160 / 0 / 245), and 5.5 (1,344 / 0 / 267) all
  enforce clean; 5.4 matched 1,290 with only the two known devcontainer
  reference artifacts (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`
  and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`).
  A first 5.2 run hit a transient reference-Lua timeout in the stack-overflow
  fixture; the isolated rerun was enforce clean.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean (9 allowlisted
  patterns); `python3 scripts/lint/check-suppressions.py` — clean (199
  suppressions); `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL UPM runtime
  payload unchanged (Unsafe was already shipped for ZString).
- `bash ./scripts/dev/pre-commit.sh` — passed.
- `python3 scripts/benchmarks/instruction-deltas.py --arms
  /tmp/opencode/ic-arms-s339-final --work-dir /tmp/opencode/ic-profiles-s339-final
  --output artifacts/instruction-deltas-s339.md --runs 4 --candidate-runs 1
  --enforce` — all four scenarios IMPROVEMENT, all gates PASS.

## Review hardening

- Addressed reviewer findings: `RefIdObject` identity allocation now uses `Interlocked.Increment` with updated thread-safety documentation on `RefIdObject`'s reference ID contract, and a concurrent-uniqueness test covers it; manual `accept_baseline` workflow dispatch now requires an explicit `baseline_ref` comparison (`mode == 'baseline'`) before advancing the accepted baseline; the `LuaValue` copy test keeps the destination alive through collection; the named-cache test chooses a non-colliding table slot instead of assuming reference-id spacing; and the new fixture no longer triggers a luacheck overwritten-value warning.

## Residual

- Unity Mono/IL2CPP runtime measurements remain blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294);
  netstandard2.1 build, direct Unsafe package reference, and UPM packaging pass.
- Remaining A5/A4.5 levers: call-frame `Reset`/argument-binding trimming,
  script-construction memory gates, coroutine lifecycle, and safe global-import
  caching remain in [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)
  and [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445).
