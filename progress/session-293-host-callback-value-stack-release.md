# Session 293 — release deferred value-stack slots before host code

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and closes the host-observable GC-timing follow-up from
[#424](https://github.com/Ambiguous-Interactive/NovaSharp/pull/424) tracked in
[#425](https://github.com/Ambiguous-Interactive/NovaSharp/issues/425). No
Lua-visible behavior, bytecode format, host API shape, or Unity payload surface
changed.

## Backlog and CI review

- Open issues: 129 across three cursor pages (50 + 50 + 29; `hasNextPage` was
  false on page three). No open pull requests or draft PRs. `main` CI was green
  at `692448ae` (Tests, CSharpier, Benchmarks, Pages; the latest Instruction
  Count run at `f0b8ce2e` passed and the nightly schedule owns that lane).
- Highest gameplay-impact issues remain the host-process crashes and semantic
  divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  `__mode` weak tables ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)), the
  CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  and the `io.open` mode matrix ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)).
  They remain queued behind the active A5 performance lane.

## Investigation and decision

Session 284 deferred clearing cropped value-stack slots to execution
boundaries. The OpenAI review on PR #424 found that a host callback inside a
long execution can force a full GC and still observe a weak reference to a
host object discarded by an earlier Lua call return. Issue #425 proposed either
clearing before CLR callbacks/descriptor handoffs (option 1) or adding a
host-called trim hook (option 2).

Option 1 was chosen: it removes the observation without requiring every host to
cooperate, and preserves the measured gain because `ClearDeadRange` stays off
ordinary Lua-to-Lua returns. The first implementation put a release call in
`CallbackFunction`'s shared invocation methods. That version failed the
deterministic instruction gate (`OneResultCall` +0.85% and `CoroutineResume`
+0.55%) because inlining added 12–20 instructions and a few hundred bytes of
zero-initialized frame to hot callback wrappers, including
`Script.CallValues` and `CallbackFunction.InvokeArgumentViewStack`, even when no
deferred range existed.

The final design checks the deferred high-water directly at the points that
hand control to host code, with no `Array.Clear` on ordinary Lua returns:

- `FastStack<T>.HasDeferredClear` is a single field comparison
  (`_deferredClearTop > _headIdx`); the profiling `FastStackDynamic` returns
  false because `List<T>.RemoveRange` clears eagerly.
- `Processor.ReleaseDeferredValueStackSlots()` checks that flag and calls
  `ClearDeadRange` only when a crop left dead slots. VM CLR-call entry points,
  `__close`/message-handler/continuation paths, and direct VM descriptor
  writes call it before invoking or dispatching host code.
- `ScriptExecutionContext.ReleaseDeferredValueStackSlots()` routes the check to
  the active processor, and `Script.ReleaseDeferredValueStackSlots()` does the
  same through the main processor. They are called from direct fixed/span/array
  call paths, error-handling callbacks, CLR-coroutine resume, and
  `Script.CallValues` / `Script.CallDirectTarget` CLR branches.
- Descriptor handoffs go through `UserDataAccess` and the two direct
  `Descriptor.SetIndex` sites; `DispatchingUserDataDescriptor.ExecuteIndexer`
  also releases before its callback. The generated `LuaObjectType<T>` and file
  userdata descriptors inherit the same release through those paths.
- Callbacks run from CoreLib (`ErrorHandlingModule` owner handlers and
  `Coroutine` CLR callback resume) release before their direct nested calls.
- Sandbox limit/access callbacks (`OnInstructionLimitExceeded`,
  `OnMemoryLimitExceeded`, `OnRecursionLimitExceeded`,
  `OnCoroutineLimitExceeded`, `OnFunctionAccessDenied`, `OnModuleAccessDenied`),
  direct host option hooks (print/warn sinks, debug input, script loader,
  random and time providers), debugger callbacks, descriptor `AsString` display
  formatting, and the exception-unwind error handler invoke all release before
  handing control to host code. Nested CLR-to-Lua calls (`LeaveProcessor` when
  not outermost) clear the crop tail before returning to the host caller.
- Continuation entry points still release before invoking their callback, so
  protected calls (`pcall`/`xpcall`) and `tostring` continuations pay the
  deferred check on protected returns; ordinary Lua-to-Lua returns do not.
- `Script.ReleaseDeferredValueStackSlots` checks the processor's best-effort
  thread owner before writing and skips unowned processors, so a cross-thread
  host call on an unsupported concurrent `Script` use cannot observe an
  unowned transition or clear slots owned by another thread; VM-internal call
  sites already run on the owning thread.

With the checks at those sites the added work is 4 instructions per VM CLR
callback in the deterministic profile and none on ordinary Lua-return paths.

## Change

- Added `FastStack<T>.HasDeferredClear` and the matching constant-false
  `FastStackDynamic<T>.HasDeferredClear`.
- Added `Processor.ReleaseDeferredValueStackSlots`,
  `Script.ReleaseDeferredValueStackSlots`, and
  `ScriptExecutionContext.ReleaseDeferredValueStackSlots` and wired them into
  VM CLR calls, metamethods, continuations, error handlers, descriptor
  dispatch, direct script calls, and the CoreLib/Coroutine re-entry paths.
- Added `DeferredValueStackClearTUnitTests.HostCallbackReleasesDeferredValueStackSlots`
  (all Lua versions) with fixture
  `HostCallbackReleasesDeferredValueStackSlots.lua`. It drops a host-created
  table through a Lua call return and forces full GC from a legacy callback, an
  argument-view callback, a no-context callback, a `__index` metamethod, an
  `xpcall` error handler (with the protected function creating and discarding
  the table and raising a VM indexing error without another CLR call), a
  nested `ScriptExecutionContext.Call` back into Lua, and a userdata
  descriptor's `TryIndex`, asserting each observes the table collected. The test was red on all five versions before the production
  change. Added `ScriptReleaseSkipsProcessorOwnedByAnotherThread` to pin the
  cross-thread ownership guard.
- Documented the host-visible value lifetime guarantee in
  `docs/HostApi.md#value-lifetime` and updated `PLAN.md`.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests,
base `692448ae`, artifact `artifacts/instruction-deltas-s293.md`):

| Scenario | Baseline quiet median | Candidate quiet median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 10,208,063 | 10,208,080 | **+0.000%** | +0.016% | −0.116% | equal | **PASS** |
| `OneResultCall` | 16,320,417 | 16,324,513 | +0.025% | +0.028% | +0.376% | equal | **PASS** |
| `CoroutineResume` | 15,019,410 | 15,039,895 | +0.136% | −0.054% | −0.389% | equal | **PASS** |
| `TableGetSet` | 31,059,827 | 31,059,735 | −0.000% | −0.002% | −0.331% | equal | **PASS** |

All quiet, total, native, and digest gates passed with 0.0000% baseline spread
and at most 0.0058% null-arm spread. The quiet changes are 16,388 instructions
in `Processor.InternalExecCallClrFast` (+4 per CLR callback across 4,097
callbacks: the initial resume plus 4,096 loop resumes) and one extra guard
instruction per function call in `CheckSandboxCallStackDepth` (+4,096
`OneResultCall`, +4,097 `CoroutineResume`) after adding the sandbox callback
release; `ExecIncr` and `TableGetSet` quiet self instructions are effectively
identical.

## Timed benchmarks

Timed probes are saved binaries built from base `692448ae` (A) and the final
branch (B), run pinned to CPUs 2–3 with `DOTNET_TieredCompilation=0`, ABBA order,
three pairs, seven rounds per run, best of seven `Process.TotalProcessorTime`.
The probes report zero steady-state allocated bytes per run on both arms.

| Workload | Base mean | Branch mean | Paired delta median | Pair deltas | Gate |
| --- | ---: | ---: | ---: | --- | --- |
| `FibonacciRecursive` (`fib(30)`) | 201,028.7 µs | 198,662.7 µs | −1.28% | −1.47%, −1.28%, −0.78% | neutral/noise |
| `TowerOfHanoi` | 3,644.9 µs | 3,554.4 µs | −3.34% | −0.62%, −3.34%, −3.44% | neutral/noise |
| `CoroutinePingPong` | 178.6 µs | 176.3 µs | −1.18% | −0.82%, −1.18%, −1.94% | neutral/noise |
| `HostCallback` (200k Lua→CLR calls/run) | 28,612.2 µs | 29,278.0 µs | −0.68% | −2.86%, −0.68%, +10.33% | noisy; +0.7–1.1% cost in earlier runs |

Earlier three-pair runs on the same final host measured `FibonacciRecursive`
−0.72%, `TowerOfHanoi` −0.67%, `CoroutinePingPong` +1.12% and +0.60%, and
`HostCallback` +0.72%/+1.10% mean/median, showing the shared host moves the
Lua-heavy probes by a few percent in either direction across windows. The
host-callback probe includes the intended four-instruction release check per
call and reports 0 B per run on both arms; deterministic callgrind is the
regression gate for this slice.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 17,214 passed, 0 failed, 0 skipped.
- Focused `DeferredValueStackClearTUnitTests` — 23 passed; `FastStackTUnitTests`
  — 31 passed.
- Full Lua comparison 5.1–5.5: 5.1 (1127/236), 5.2 (924/178), 5.3 (1115/292),
  and 5.5 (1295/314) match reference exactly; 5.4 reproduces only the two known
  devcontainer reference artifacts (local 5.4.4 vs CI 5.4.7).
- Corpus extraction — 2,237 snippets, 533 NovaSharp-only, 1,704 comparable;
  `python3 -m unittest tools.test_lua_fixture_metadata` — 6/6 passed.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the unchanged 4-DLL runtime payload.
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `check-suppressions.py`, `check-plan-hygiene.py`,
  `check-platform-testhooks.py`, `check-test-finally.py`,
  `check-temp-path-usage.py`, and `scripts/ci/check_markdown_links.py` — clean.
- `dotnet tool run csharpier format` on changed files — clean.
- `bash ./scripts/dev/pre-commit.sh` — passed.

## Residual

- Remaining A5 items stay in [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438)
  (loop/arithmetic helpers and flat-fetch/switch candidates) and
  [#434](https://github.com/Ambiguous-Interactive/NovaSharp/issues/434)
  (post-execution instruction-store growth).
