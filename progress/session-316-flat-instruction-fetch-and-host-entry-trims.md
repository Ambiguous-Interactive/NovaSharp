# Session 316 — cached flat instruction fetch and host-entry trimming

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the remaining hot-helper work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 125 across paginated API responses (`per_page=50`,
  pages 1–3 = 50 + 50 + 25, page 4 empty). No open or draft pull requests.
  `main` CI at `884ed424` was green for Tests, Benchmarks, CSharpier, and Pages.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#322` backward-goto close ordering, `#365`–`#381` io/string
  edge cases) and the blocked Unity Mono/IL2CPP execution evidence in `#294`.
  This slice takes the active A5 instruction-fetch and host-entry lane named in
  `PLAN.md`.

## Change

- **Cached flat instruction fetch.** `RunPlainDispatchLoop` and
  `RunInstrumentedDispatchLoop` snapshot the contiguous flat instruction storage
  into a `ReadOnlySpan<Instruction>` once per execution entry. The hot
  `FetchExecutable` path performs one span bounds check and reads by reference
  without reloading `InstructionStore.Count`, `_flat`, or a second array length
  on every dispatch. `FetchExecutableSlow` refreshes the cached span when a
  dynamic `load` appends instructions to the executing chunk, or falls through
  to `InstructionStore.GetExecutable` for paged/segmented fallback storage and
  malformed-index rejection. Both plain and instrumented loops share the same
  cache contract.
- **ExecArgs fast-path split.** `ExecArgs` keeps the zero-parameter and
  single-parameter paths compact, moves the zero-symbol stack-range validation to
  a non-inlined helper, and passes only the frame, instruction, and argument
  count to `ExecArgsGeneral`, which now reads the local scope and symbol list on
  the slow path. Kept out of line so the dispatch frame does not grow.
- **Host-entry call-path trimming.** `EnterProcessor` passes its already
  resolved thread id into `AcquireCallFrameCache(int threadId)` instead of
  querying `Environment.CurrentManagedThreadId` twice per outermost entry.
  `GetThreadId()` now consistently uses `Environment.CurrentManagedThreadId`
  across ownership, cache acquisition, recycle, and trim checks instead of its
  legacy constant fallback, so all cache-owner validations share one identity
  namespace. `Processor.ActiveProcessor` and `Script.ThrowIfDisposed` are
  aggressively inlined. Removed redundant per-overload `try`/`catch`
  compatibility-context guards around direct
  `_mainProcessor.Call`/`CallFunctionWithoutArguments`/`CallChunk` calls in
  `Script`; `Processor.CallCore` and `CallChunkCore` now wrap their `finally`
  cleanup in one outermost `catch (InterpreterException)` so exceptions from
  processor teardown are also decorated exactly once. Simplified
  `ExecuteTrustedCompiledFunction(ReadOnlySpan<LuaValue>)` to direct arity calls
  instead of boxed state tuples and compatibility-guard delegates.
- **Argument-view constructor.** The contiguous-span `CallbackArgumentsView`
  constructor now uses `this = default` with `AggressiveInlining`, avoiding
  per-call writes of unused fixed-argument and list fields while preserving
  every field read by span-backed views.
- **Coverage.** Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/HotInstructionFetchRefreshesAfterDynamicLoad.lua`
  and matching C# test running plain, sandbox-instrumented, and stepping
  debugger dispatch loops: `load`/`loadstring` appends chunks inside a loop,
  calls them, exercises pcall, and resumes a coroutine, verifying the cached
  span refreshes after stream growth. Added
  `HotInstructionFetchRefreshesFlatWithSlackInPlace` covering the slack
  in-place append path across all three dispatch modes,
  `MalformedJumpTargetsRejectAcrossDispatchModes` covering invalid positive and
  negative jump targets, and `ExecutionEndedExceptionKeepsCompatibilityContext`
  covering teardown exception decoration. Added all-version facade test
  `NovaSharpFacadeSmokeTUnitTests.FacadeCallsAppendCompatibilitySuffixOnce`
  covering `LuaFunction.Call` arities 0–3 and `LuaEngine.Call(span)` errors
  with exactly one `[compatibility:` suffix.

Rejected during profiling: replacing `ClearDeadRange`'s `Array.Clear` with a
small zero-store loop regressed OneResultCall by +0.91% (inlined loop grew
`LeaveProcessor` by 311k instructions; reverted); caching `GetThreadId` in a
thread-static regressed OneResultCall by +0.76% and CoroutineResume by +0.82%
(TLS access cost; reverted); caching `DebugContext` in a local was neutral at
~1k instructions (reverted); aggressively inlining `ExecArgs` saved 160k in
OneResultCall but added 49k to CoroutineResume's dispatch loop (kept out of
line).

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --runs 4
--candidate-runs 1`, identical output digests, base `884ed424`, artifact
`artifacts/instruction-deltas-s316.md`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 7,589,527 | 7,289,864 | **−3.948%** | −3.967% | −0.414% | equal | **IMPROVEMENT** |
| `OneResultCall` | 10,782,649 | 10,426,115 | **−3.307%** | −3.302% | +0.045% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 9,931,404 | 9,673,203 | **−2.600%** | −2.580% | −0.004% | equal | **IMPROVEMENT** |
| `TableGetSet` | 23,116,356 | 22,208,653 | **−3.927%** | −3.935% | −0.373% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed with 0.0000% baseline
spread and at most 0.0014% leave-one-out null spread. Largest quiet wins include
`RunPlainDispatchLoop` −895,494 in `TableGetSet`, −297,606 in `ExecIncr`,
−94,220 in `OneResultCall`, and −40,974 in `CoroutineResume`;
`Script.CallValuesValidated` −192,512 in `OneResultCall`;
`CallbackArgumentsView` constructor −221,238 plus `InvokeArgumentViewStack`
+106,522 in `CoroutineResume`; `AcquireCallFrameCache` −69,666 in
`OneResultCall`/`CoroutineResume`; and `ActiveProcessor` getter
−49,176/−57,370.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,314 passed, 0 failed, 0 skipped.
- Focused suites: `CompilerDispatchFolding` (140), `NovaSharpFacadeSmoke`
  (190), and `ByteCode` (133) all passed.
- Full Lua fixture comparisons after the changes:
  - Lua 5.1 — 1,144 match / 0 mismatch / 170 both-error.
  - Lua 5.2 — 943 match / 0 mismatch / 131 both-error.
  - Lua 5.3 — 1,134 match / 0 mismatch / 245 both-error.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,264 match / 2 known devcontainer
    reference artifacts / 255 both-error
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`).
  - Lua 5.5 — 1,317 match / 0 mismatch / 267 both-error.
- `python3 tools/lua_error_ratchet.py` against the five comparison reports —
  0 new, 0 changed, 0 missing (10 removed stale baseline entries allowed).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074
  snippets (438 NovaSharp-only, 1,636 comparable);
  `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- New fixture executed directly with reference `lua5.1`–`lua5.5` — all printed
  and returned `463`.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  four-DLL runtime payload (Unsafe, Infrastructure, Interpreter, ZString).
- `python3 scripts/lint/check-plan-hygiene.py`,
  `check-vm-hotpath-allocations.py`, `check-suppressions.py`,
  `check-platform-testhooks.py`, `check-test-finally.py`,
  `check-temp-path-usage.py`, `check-tooling-consistency.py`,
  `check-console-capture-semaphore.py` / naming, namespace, spelling, skill
  index, Markdown links, and Liquid checks — clean.
- `dotnet tool run csharpier check` on changed C# files — clean.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed; refreshed
  `docs/audits/documentation_audit.log`.

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for opcode-switch and remaining `InternalExecCall` frame probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP synchronous re-entry stack measurements.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
