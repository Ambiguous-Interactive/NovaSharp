# Session 311 — hot call, coroutine resume, table fast paths, and startup registration

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the remaining hot-helper work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438), closes
[#475](https://github.com/Ambiguous-Interactive/NovaSharp/issues/475), and
removes the duplicate coroutine argument carrier. No Lua-visible behavior,
bytecode format, public facade API, or Unity payload dependency changed.

## Backlog and CI review

- Open issues at start: 125 across three cursor pages (50 + 50 + 25; the final
  page reported `hasNextPage: false`, matching `totalCount: 125`). No open or
  draft pull requests from previous sessions. `main` CI at `25ee09cc` was green
  for Tests, Benchmarks, CSharpier, and Pages. The Dependabot PR
  [#477](https://github.com/Ambiguous-Interactive/NovaSharp/pull/477) was green
  and already merged to `60ea00d8`.
- Highest gameplay-impact open issues remain the semantic divergences (#415 weak
  tables, #322 backward-goto close ordering, #365–#381 io/string edge cases)
  and the blocked Unity Mono/IL2CPP execution evidence in #294. This slice stays
  in the active A5 call/VM performance lane while keeping the Unity stack budget
  and netstandard2.1 payload unchanged.

## Change

- **Deferred value-stack removals.** `FastStack.RemoveLastDeferred` drops top
  slots and records the dead high-water mark; `ClearDeadRange` releases them at
  host callbacks, coroutine suspension, and outermost execution end, matching
  `CropAtCount`. All VM `_valueStack.RemoveLast` sites now use the deferred form,
  removing per-operand zero stores from arithmetic, table index get/set, and
  call-result paths. Existing `RemoveLast` keeps its immediate-clear contract.
- **Coroutine resume arguments.** The 315-line `ClrCallArguments` ref struct in
  `Processor.cs` is gone. Coroutine resume now threads a `ReadOnlySpan<LuaValue>`
  through `ProcessorCoroutines`, using the existing `CallArguments2`..`7`
  sequential stack carriers for fixed arities and preserving array-backed tuple
  identity when the array overload is used. `Processor.InternalExecCallClrFast`
  and `InternalExecTailCallClrFast` share `CompleteClrFastCall`, which handles
  the yield path inline (the old `InternalCheckForTailRequests` call materialized
  a default `LuaValue` argument list on every coroutine yield) and only calls the
  full tail-request handler for actual tail-call requests.
- **Callback ownership and argument view.** `CallbackFunction` checks its own
  script owner directly instead of routing through the interface extension on
  every callback invocation (preserving the exact foreign-script error), and the
  span `CallbackArgumentsView` constructor skips expansion work for scalar last
  arguments and inlines into the stack-backed bridge.
- **Host facade call validation.** `Script.CallValuesValidated` overloads contain
  the execution/error-decoration body behind the existing `CallValues` ownership
  checks; `LuaFunction` and `LuaEngine` call the validated variants after their
  existing public facade validation, removing duplicate owner checks on ordinary
  host calls.
- **Table integer fast paths.** `TableStorage.TryGetNonNilInt` skips the occupancy
  bitmap when a dense array slot already holds a non-nil value;
  `TableStorage.TrySetIntExistingNonNil` updates a dense non-nil slot directly and
  reports prior-NaN length invalidation without copying a full `LuaValue` result
  through an `out` parameter. `FindStringHashed` inlines into the named-index
  callers.
- **Startup name normalization.** `InteropNaming.NormalizeUppercaseRuns` returns
  already-normalized ASCII identifiers and handles all-lowercase ASCII names
  without the general per-character Unicode/word-boundary loop;
  `ModuleRegister.GetModuleNameVariants` avoids allocating lowercase variants
  when the name already starts lowercase.
- **Deterministic performance harness seed (#475).** `PerfScenarios` pins the
  string hash seed for its process through an internal hook; production scripts
  keep the random per-process seed. `docs/performance/noise-floor.md` records the
  decision.
- **Regression coverage.** Added the all-version fixture
  `CompilerDispatchFoldingTUnitTests/HotPathResumeAndTableSemantics.lua` and
  C# test covering coroutine resume arities, dense/sparse table writes, NaN
  length invalidation, and normalized module names across plain, instrumented,
  and debugger dispatch modes. Added
  `ProcessorCoroutineModuleTUnitTests.SuspendedResumeSixSevenAndSpanValuesPreserveArity`
  and `FastStackTUnitTests.RemoveLastDeferredClearsOnDeadRangeBoundary` /
  `RemoveLastDeferredThrowsWhenCountExceeded`.

## Deterministic instruction counts

Saved-arm callgrind run (`python3 scripts/benchmarks/instruction-deltas.py
--arms /tmp/opencode/ic-arms-s311
--work-dir /tmp/opencode/ic-profiles-s311-final3
--output artifacts/instruction-deltas-s311.md --runs 4 --candidate-runs 1
--enforce`; four baseline runs, one candidate run per scenario, identical output
digests, base `25ee09cc`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 8,183,968 | 7,908,505 | **−3.366%** | −3.388% | −0.039% | 0.0000% | 0.0013% | 0.059% | equal | **IMPROVEMENT** |
| `OneResultCall` | 12,809,392 | 12,058,095 | **−5.865%** | −5.730% | +0.211% | 0.0000% | 0.0000% | 0.037% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 12,190,298 | 10,956,292 | **−10.123%** | −10.097% | −0.500% | 0.0000% | 0.0026% | 0.459% | equal | **IMPROVEMENT** |
| `TableGetSet` | 25,666,579 | 24,250,359 | **−5.518%** | −5.511% | +0.530% | 0.0000% | 0.0004% | 0.012% | equal | **IMPROVEMENT** |

All four scenarios passed the quiet, total, native, and output-digest gates.
The deterministic `PerfScenarios` seed keeps candidate hash-collision behavior
repeatable; the baseline arm was built before the #475 pin and its four runs
sampled the old random seed, reflected in the excluded noise column.

### Rejected experiments

- `[MethodImpl(AggressiveInlining)]` on `TableStorage.FindStringHashed` and the
  span `CallbackArgumentsView` constructor lowered runtime JIT self counts
  further (CoroutineResume −11.2%) but raised `libclrjit` native instructions
  about 4% across every scenario and failed the native-instruction gate. Both
  attributes were removed; the scalar-count fast path and method split were kept.
  The lesson is recorded in
  `.llm/skills/aggressive-inlining/references/REFERENCE.md`.

## Validation

- `dotnet build src/NovaSharp.sln -c Release -nologo` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,252 passed, 0 failed, 0 skipped.
- Full Lua fixture comparison after adding the fixtures (2,611 total):
  - Lua 5.1 — 1,139 match / 0 mismatch / 170 both-error; enforce passed.
  - Lua 5.2 — 938 match / 0 mismatch / 131 both-error; enforce passed.
  - Lua 5.3 — 1,129 match / 0 mismatch / 245 both-error; enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,259 match / 2 known devcontainer
    reference artifacts (`TableLibraryIndexedAccessTUnitTests.OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests.GenericForClosingValueFollowsLexicalExitOrder`)
    / 255 both-error; ratchet 0 new/changed.
  - Lua 5.5 — 1,312 match / 0 mismatch / 267 both-error; enforce passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074 snippets
  (438 NovaSharp-only, 1,636 comparable); `python3 tools/test_lua_fixture_metadata.py`
  — 3 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  4-DLL runtime payload (`System.Runtime.CompilerServices.Unsafe` plus the
  infrastructure, interpreter, and ZString assemblies).
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `python3 scripts/lint/check-plan-hygiene.py` — clean.
- Same-host `CpuProbe` spot check: `fib(30)` 175.7 ms vs NLua 53.2 ms
  (**3.30x**), `TowerOfHanoi` 2.76 ms vs NLua 0.714 ms (**3.86x**), 160 B/op
  unchanged.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- OpenAI review identified an unbounded `stackalloc` in the all-lowercase name
  normalization fast path; fixed with the same 256-char stack/heap threshold as
  the general path and added
  `ModuleRegisterTUnitTests.NormalizeUppercaseRunsHandlesLongLowercaseNames`
  (passed).
- Adversarial review identified missing `FastStackDynamic.RemoveLastDeferred`
  for the `USE_DYNAMIC_STACKS` profiling build; added the validating delegation
  and updated `FastStackDynamicTUnitTests.RemoveAndCropPruneTailElements` to use
  it. The dynamic build still has pre-existing missing `PeekReference`/
  `ReplaceTop`/`CropAtCountKeepingTop` APIs outside this slice.
- OpenAI review identified `@source`/`@test` tags in the generated coroutine
  fixture; replaced the inline test snippets with a hand-authored fixture that
  uses only the three permitted top-level tags and removed the generated `_1`
  file and manifest entries (focused test 5/5 passed).
- CodeRabbit review found that the resume-arity fixture measured arity after
  assigning fixed locals; switched both fixture functions to `capture(...)` so
  extra resume values fail the assertions. Its userdata-read finding is already
  covered by `UserDataAccess.TryIndex`, which calls
  `script?.ReleaseDeferredValueStackSlots()` immediately before
  `descriptor.TryIndex`; added a fixture/C# regression check for a userdata read
  after a dead temporary without duplicating the release call (focused test 5/5
  passed).

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for comparison/bitwise slow-path tuning, `ExecForLoop`/`InternalExecCall`
  frame probes, and flat-fetch/opcode-switch probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP stack measurements; the x86-64 synchronous re-entry
  budget was not changed by this slice.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
