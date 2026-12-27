# Session 334 — lazy coroutine materialization and deferred frame-cache storage

Advances the Phase A5 coroutine lifecycle and call-frame gates in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) with
Unity-compatible dependency, stack, and netstandard2.1 constraints preserved.
No Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 125 across cursor pages 50 + 50 + 25 + 0 (page 4
  returned zero, so pagination is exhausted). No open or draft pull requests.
  `main` CI at `6daa2fb9` was green for CSharpier, Benchmarks, Tests, and Pages;
  Instruction Count is schedule/manual-only and did not run for that push.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice closes the coroutine
  creation allocation gate in `#108` while keeping the active Unity-compatible
  call-path lane moving.

## Change

- **Coroutine handles materialize their processor lazily.** `new
  Coroutine(Processor, Closure)` stores the entry closure on the handle and
  registers memory statistics without allocating a child `Processor`, VM stacks,
  or spare-frame storage. `EnsureProcessor` inlines the hot null check and
  `MaterializeProcessor` publishes one child processor through a lock-free
  `Interlocked.CompareExchange` for concurrent first-entry hosts.
  `State` reports `NotStarted` until materialization; first resume, close,
  debugger/auto-yield access, recycle, and test-processor access materialize as
  needed. `GetProcessorForTests` and `ForceStateForTests` preserve their
  existing behavior for instantiated processors and CLR-callback coroutines.
- **The entry closure stays off the value stack until the first resume.**
  `Processor` stores `_initialClosure` instead of pushing it into
  `_valueStack` during creation, so a never-resumed coroutine owns no
  value-storage array. `PushNotStartedStackFrame` pushes the closure and builds
  the entry frame on first resume, rolling the value stack back and releasing
  the closure if setup throws; `CloseCoroutine` and `RecycleCoroutine` release
  the closure on their dead/never-started paths.
- **Spare call-frame storage follows processor materialization.** The 32-slot
  `CallStackItem[]` remains owned by Processor constructors, but a lazy
  coroutine handle constructs no processor at creation, so never-resumed
  coroutines still retain no spare-frame array. Because the array is allocated
  when `CreateCoroutineProcessor` materializes the processor before entering the
  VM loop, Lua opcode and return paths stay allocation-free.
- **Coverage.** Added the all-version fixture
  `CoroutineLifecycleTUnitTests/DeferredMaterializationPreservesLifecycle.lua`
  and C# test `DeferredMaterializationPreservesLifecycle` covering never-started
  status, one-shot resume, yield/resume arguments, `coroutine.wrap`, dead
  resume, and plain/sandbox-instrumented/stepping-debugger dispatch modes.
  Tightened the `AllocationBaselineTUnitTests` `CoroutineCreate` budget from
  1,024 to 256 B/op and the `CoroutineModuleTUnitTests`
  `CoroutineCreationDoesNotPreallocateValueStorage` threshold from 2,048 to
  256 B/op; updated `CreatedCoroutineUsesSmallGrowableStacks` to assert empty
  stacks before first resume.

## Measurements

Same-host allocation probe over warmed loops (`CoreModulePresets.Complete`,
Lua 5.4, Release):

| Scenario | Before (`6daa2fb9`) | After | Delta |
| --- | ---: | ---: | ---: |
| `CoroutineCreate` | 888 B/op | **144 B/op** | **−83.8%** |
| `CoroutineResume` | 0 B/op | 0 B/op | unchanged |
| `CoroutineResumeMultiValue` | 96 B/op | 96 B/op | unchanged |
| `OneResultCall` | 0 B/op | 0 B/op | unchanged |
| `InteropCallback` | 0 B/op | 0 B/op | unchanged |
| `TableGetSet` | 0 B/op | 0 B/op | unchanged |

The remaining creation allocation is the coroutine handle plus its weak
memory-statistics reference; the processor and stacks move to the first resume,
so the total create-and-first-resume allocation is unchanged while never-resumed
handles retain no VM storage.

## Review hardening

- An independent adversarial review and the PR reviewers flagged that failed
  first-resume setup and recycling could retain the deferred entry closure, that
  the processor publication fast path needed an acquire read, and that the
  lazy handle should preserve its original parent processor rather than assuming
  the script main processor. The code now clears `_initialClosure` in a
  `PushNotStartedStackFrame` `finally` and on recycle, reads `_processor` via
  `Volatile.Read`, stores the creating parent processor on the handle, reports
  deferred memory-statistics overhead separately from the conservative sandbox
  allocation charge, and guards CLR-callback diagnostic access with consistent
  `InvalidOperationException`s. Added deterministic `InitialClosureForTests`
  regression tests for failed first-resume and recycle closure release plus
  callback diagnostic access. A follow-up review correctly rejected allocating
  the spare-frame array on the first returned Lua frame; the final design
  allocates it with the freshly materialized processor before the VM loop,
  keeping the Lua call/return path allocation-free.

## Rejected probe

- Allocating `_retainedCallFrames` lazily in `AcquireCallFrameCache` added
  +0.979% quiet instructions to `CoroutineResume` (the check runs on every
  outermost entry, including every resume). Allocating it on the first returned
  frame removed that regression but put a one-time allocation inside the Lua
  return path; the final design keeps the array in processor construction,
  which now runs only when a lazy coroutine materializes, before the VM loop.
  The remaining +0.196% quiet in `CoroutineResume` is the acquire read and state
  null checks on each resume and yield; it is accepted against the −83.8%
  creation reduction and remains below the 0.5% gate.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,402 passed, 0 failed, 0 skipped.
- Focused suites: `CoroutineLifecycle` (134, including
  `FailedFirstResumeReleasesDeferredEntryClosure`,
  `RecycleReleasesDeferredEntryClosure`,
  `CallbackCoroutineDiagnosticAccessUsesInvalidOperation`, and
  `DeferredMaterializationPreservesLifecycle` × 5 versions),
  `ProcessorCoreLifecycle` (49), `AllocationBaseline` (8), `VmStackCeiling`
  (35), and `CoroutineCreationDoesNotPreallocateValueStorage` (1) — all passed.
- Full Lua fixture comparisons (2,639 fixtures per version):
  - Lua 5.1 — 1,162 match / 0 mismatch / 170 both-error; enforced ratchet
    passed.
  - Lua 5.2 — 961 / 0 / 131; enforced ratchet passed.
  - Lua 5.3 — 1,152 / 0 / 245; enforced ratchet passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,282 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; monitor mode passed.
  - Lua 5.5 — 1,336 / 0 / 267; enforced ratchet passed.
  - The new fixture matched reference Lua 5.1–5.5 directly.
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,079
  snippets, no generated manifest diff.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL runtime
  payload unchanged.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean (9 allowlisted
  patterns).
- Deterministic callgrind counts (`artifacts/instruction-deltas-s334.md`,
  baseline `6daa2fb9`, four baseline runs plus one candidate profile per
  scenario; equal output digests):

  | Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Gate |
  | --- | ---: | ---: | ---: | ---: | ---: | --- |
  | `ExecIncr` | 6,705,205 | 6,705,205 | +0.000% | +0.036% | +0.260% | **PASS** |
  | `OneResultCall` | 9,584,672 | 9,584,672 | +0.000% | +0.014% | +0.021% | **PASS** |
  | `CoroutineResume` | 8,381,885 | 8,398,321 | +0.196% | +0.216% | +0.399% | **PASS** |
  | `TableGetSet` | 20,793,252 | 20,793,252 | +0.000% | +0.013% | +0.481% | **PASS** |
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links,
  documentation/naming/spelling audits, fixture catalog, branding, namespace
  alignment, tooling consistency, PLAN hygiene, VM hot-path allocation lint,
  suppression/test lint, LLM skill index, and Liquid checks).

## Residual

- [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) remains
  open for the remaining Phase A5 call-frame, script-construction, and
  coroutine lifecycle gates.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP re-entry stack measurements blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
