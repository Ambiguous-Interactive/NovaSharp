# Session 335 — two-argument entry binding and unified host-entry execution state

Advances the Phase A5 call-path and host-entry work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) and the
synchronous CLR-to-Lua re-entry work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445), with
Unity-compatible dependency and stack constraints preserved. No Lua-visible
behavior, bytecode format, public facade API, or Unity payload dependency
changed.

## Backlog and CI review

- Open issues at start: 125 across MCP cursor pages 50 + 50 + 25, with
  `pageInfo.hasNextPage: false` on the final page (pagination exhausted). No
  open or draft pull requests. `main` CI at `28ff2dc4` was green for CSharpier,
  Benchmarks, Tests, Pages, and the scheduled Instruction Count workflow.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice continues the active
  host-entry/call-path lane in `#108`/`#445` and the CLR-to-Lua interop
  optimizations requested by the objective.

## Change

- **Two-parameter entry binding fast path.** `ExecArgsGeneral` binds plain
  two-parameter signatures with zero, one, or two scalar arguments directly into
  the frame's local slots without the varargs/tuple machinery. Varargs
  signatures, trailing tuples, trailing zero-value argument adjustments, and
  non-final zero-value arguments fall back to the existing normalization paths
  so Lua 5.1–5.5 argument-adjustment semantics remain exact.
- **Single-reservation host-entry argument push.** `FastStack` gained an
  internal `AppendUninitialized(count)` helper that validates capacity/ceiling
  before advancing the head and returns a span over the reserved slots.
  `PushAdjustedArgumentsGeneral` uses it for the common two-scalar-argument
  host call shape, falling back for tuple expansion and zero-value normalization.
  `Processor.Call` 4–7 argument overloads now pass immutable `LuaValue`
  arguments by readonly reference, matching the 0–3 argument paths.
- **Unified thread ownership and call-frame cache state.** Processor ownership
  and spare-frame cache state previously lived in separate atomic fields, so an
  outermost host entry performed two atomic compare-exchanges and release
  performed an interlocked exchange plus a separate owner write. Both now share
  one 64-bit `_executionState` word: cache state in the high bits and the owner
  token in the low bits. An outermost entry claims both with one compare-exchange
  and releases both with one exchange; same-thread nested entries take a
  lock-free read path. Trimming, recycle acquire/release, cache drain, debugger
  reentry, and cross-thread rejection keep their existing state-machine
  contracts, with contention/trimming handled in out-of-line helpers.
- **Coverage.** Added the all-version fixture
  `CompilerDispatchFoldingTUnitTests/TwoArgumentEntryAndHostCallsMatchAcrossDispatchModes.lua`
  and matching C# test covering plain, sandbox-instrumented, and
  stepping-debugger dispatch modes: two-parameter calls with zero/one/two/three
  arguments, nil, trailing tuple expansion, non-final tuple and zero-value
  arguments, varargs signatures, method calls, recursion, and coroutine
  resume/yield, plus facade `LuaFunction.Call` and internal `Script.CallValues`
  host entries including trailing/non-final `Void` and tuple arguments. Added
  `ProcessorCoreLifecycleTUnitTests.TrimmingWaitClaimReportsSuccessfulOwnership`
  to pin the trimming-claim return contract.

## Measurements

Deterministic callgrind instruction-count gates (`artifacts/instruction-deltas-s335.md`,
baseline `28ff2dc4`; four baseline runs plus one candidate profile per scenario;
equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Null-arm spread | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,704,458 | 6,703,941 | −0.008% | −0.017% | +0.769% | 0.0000% | **PASS** |
| `OneResultCall` | 9,584,226 | 9,551,446 | −0.342% | −0.376% | −0.185% | 0.0011% | **PASS** |
| `CoroutineResume` | 8,396,376 | 8,367,689 | −0.342% | −0.335% | +0.379% | 0.0074% | **PASS** |
| `TableGetSet` | 20,792,577 | 20,759,292 | −0.160% | −0.157% | +0.832% | 0.0005% | **PASS** |

All quiet, total, native, and output-digest gates passed. Largest quiet method
wins are `EnterProcessor` (−24,588 OneResultCall, −20,493 CoroutineResume,
−3,390 across ExecIncr/TableGetSet at their call counts), `LeaveProcessor` and
`ReleaseCallFrameCache` (−4,098 each in the call-heavy scenarios),
`ExecArgsGeneral` (−23,292 TableGetSet), and `PushAdjustedArgumentsGeneral`
(−7,936 TableGetSet).

Host-entry probe (`scratch/InteropProbe`, Lua 5.4, 200k two-argument host calls
after warmup; same-host baseline `28ff2dc4` versus candidate):

| Probe metric | Baseline | Candidate | Delta |
| --- | ---: | ---: | ---: |
| Process instructions under callgrind | 2,095,817,666 | 2,056,263,591 | **−1.89%** |
| JIT-method self instructions | 698,543,606 | 645,743,260 | **−7.56%** |
| `ExecArgsGeneral` self instructions | 74,400,049 | 38,000,053 | **−48.9%** |
| `PushAdjustedArgumentsGeneral` self instructions | 38,000,000 | 25,600,000 | **−32.6%** |
| `EnterProcessor` self instructions | 22,000,044 | 19,000,038 | **−13.6%** |
| `LeaveProcessor` + `ReleaseCallFrameCache` | 47,000,094 | 46,000,092 | **−2.1%** |

Same-run comparison benchmark (`ClrToLuaInterop`, `TwoArgAdd`, 1,000,000 calls,
`--warmupCount 1 --iterationCount 3`):

| Runtime | Mean | Allocated |
| --- | ---: | ---: |
| NovaSharp | 112.8 ns | 0 B |
| LuaCSharp | 109.0 ns | 0 B |
| NLua | 181.7 ns | 144 B |

NovaSharp is within 3.5% of LuaCSharp's mean (112.8 ns versus 109.0 ns) and
0.62× NLua's mean on the same run, while allocating 0 B per call versus 144 B
for NLua.

Same-host `scratch/StackProbe` with tiering and PGO disabled shows the
synchronous re-entry stack cost unchanged while the shared 32-entry ceiling and
`MaxRequireDepth = 31` remain in place:

| Recursive path | B/level |
| --- | ---: |
| `string.gsub` replacement callback | 1,344 |
| `string.format('%s', self)` via `__tostring` | 1,440 |
| `table.sort` comparator callback | 1,584 |

The 1 MiB bounded re-entry and require-chain tests pass unchanged. Unity
Mono/IL2CPP execution measurements remain blocked on `#294`.

## Review hardening

- An independent adversarial review found that
  `ClaimExecutionStateWhileTrimming` returned the pre-exchange idle state after
  a successful claim while entering during a concurrent trim, which would make
  `EnterProcessor` reject and leak the claimed ownership. The helper now
  returns the claimed state on success; the
  `TrimmingWaitClaimReportsSuccessfulOwnership` regression test pins the
  contract, and the recycle/trim/ownership suites cover the combined state
  transitions.
- The review also flagged the stale XML doc reference to the removed
  `ClaimExecutionState` helper and the test hook's ability to encode an
  owner-with-idle-cache state; both were corrected, and all changed C# files use
  the repository's CRLF convention.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,408 passed, 0 failed, 0 skipped.
- Focused suites: `CompilerDispatchFolding` (208), `ProcessorCoreLifecycle`
  (50), `CallArgumentLayoutFastPath` (15), `CallStackItemPoolReuse` (47),
  `AllocationBaseline` (8), and `CoroutineLifecycle` (134) — passed.
- Full Lua fixture comparisons (2,640 fixtures per version):
  - Lua 5.1 — 1,163 match / 0 mismatch / 170 both-error; enforced ratchet
    passed.
  - Lua 5.2 — 962 / 0 / 131; enforced ratchet passed.
  - Lua 5.3 — 1,153 / 0 / 245; enforced ratchet passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,283 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; ratchet passed (monitor mode for local reference drift).
  - Lua 5.5 — 1,337 / 0 / 267; enforced ratchet passed.
  - The new fixture matched reference Lua 5.1–5.5 directly.
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,079
  snippets, no generated manifest diff.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL runtime
  payload unchanged.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean (9 allowlisted
  patterns).
- `python3 scripts/lint/check-suppressions.py` — clean (199 suppressions).
- `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `python3 scripts/benchmarks/count-instructions.py --self-test` and
  `instruction-deltas.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed.

## Residual

- [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) remains
  open for the remaining Phase A5 call-frame, script-construction, and
  coroutine lifecycle gates.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP re-entry stack measurements blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
