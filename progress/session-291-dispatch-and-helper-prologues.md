# Session 291 — plain-dispatch handoff boundaries and hot-helper prologues

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and closes the remaining plain-loop prologue evaluation requested by
[#436](https://github.com/Ambiguous-Interactive/NovaSharp/issues/436). No
Lua-visible behavior, bytecode format, host API, or Unity payload surface
changed.

## Backlog and CI review

- Open issues: 129 across three cursor pages (50 + 50 + 29; page 4 returned 0,
  so pagination is exhausted). No open pull requests. `main` CI was green at
  `f0b8ce2e` (Instruction Count, CSharpier, Tests, Benchmarks, Pages).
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
  They stay queued behind the active A5 performance lane.

## Investigation

The deterministic callgrind profile showed that the per-dispatch debugger check
was no longer the largest per-instruction cost in the plain loop. Hot helper
prologues and frame copies dominated alongside it:

- `ExecStoreLcl` and `AssignLocal` were separate non-inlined calls copying
  `LuaValue` through the stack on every local assignment; inlining the ordinary
  (non-to-be-closed) path removed their call/frame overhead.
- `ExecAdd` kept its numeric-coercion and metamethod/error fallback inline,
  forcing a large stack frame and spill setup on every integer/float add even
  when the slow path never ran. Moving that fallback to a non-inlined method
  reduced `ExecAdd` self instructions by 491,520 in `ExecIncr` and 983,040 in
  `TableGetSet` before the remaining changes.
- `ExecIndex` and `ExecIndexSet` kept metamethod-chain/UserData handling inline
  with the table fast path. Splitting the slow path cut their combined self
  instructions by 802,816 in `TableGetSet`.
- The plain loop checked `_debug.DebuggerAttached` on every dispatch. It now
  checks once at entry and after host-capable operations and branch boundaries,
  handing off to the instrumented loop before the next instruction; pure stack
  and frame-setup opcodes keep the tight path. `DebugContext.DebuggerAttached`
  is backed by a volatile field so an attachment from another thread is visible
  at those boundaries.

Rejected experiments, measured with the same callgrind harness:

| Experiment | Result | Decision |
| --- | ---: | --- |
| Cache `DebugContext` in `RunPlainDispatchLoop` | `RunPlainDispatchLoop` −16,187 self (−0.39%) because the pointer spilled and reloaded | Rejected; boundary checks supersede |
| Copy `instructionPtr` into a local with `try/finally` sync | `RunPlainDispatchLoop` +298,273 self (+7.13%); JIT kept the local in stack slots and reloaded it | Rejected |
| Mark `ExecForLoop` `AggressiveInlining` | `RunPlainDispatchLoop` +1,519,884, `ExecForLoop` removed −1,470,976 = +48,908 net | Rejected |

## Change

- `ProcessorInstructionLoop.RunPlainDispatchLoop` checks debugger attachment
  once at entry and after every opcode that can invoke host/metamethod/close
  work or transfer control (calls, returns, arithmetic/comparison/length/index
  operators, stores that can close, leaves/exits/clean, iterators, and branch
  opcodes). Pure stack/frame ops continue directly. This preserves same-thread
  callback attachment and observes another-thread attachment at loop/branch
  boundaries without paying a check per dispatch.
- `DebugContext.DebuggerAttached` uses a volatile backing field.
- `AssignLocal`/`ExecStoreLcl` inline the ordinary-local fast path and keep the
  to-be-closed close path behind `AssignLocalSlow`.
- `ExecAdd` keeps integer/float fast paths in the hot method and moves numeric
  coercion, metamethod scheduling, and error construction to `ExecAddSlow`.
- `ExecIndex`/`ExecIndexSet` keep the table lookup/store fast path in the hot
  methods and move the metamethod/UserData chain into `ExecIndexSlow`/
  `ExecIndexSetSlow`, carrying `skipTableLookup` so the failed first table
  probe is not repeated.
- Added `CompilerDispatchFoldingTUnitTests.HotPathFallbacksMatchAcrossDispatchModes`
  with five-version fixture `HotPathFallbacksMatchAcrossDispatchModes.lua`
  covering arithmetic metamethod/error fallbacks, table index/newindex chains,
  numeric keys, and Lua 5.4/5.5 to-be-closed locals; it runs the fixture through
  the plain loop, a sandbox-instrumented loop, and a stepping debugger loop.
- Added `DebuggerAttachedFromIndexMetamethodCallbackSwitchesToInstrumentedLoop`
  and its `@novasharp-only` extracted fixture to pin the table-index slow path's
  debugger handoff; the corpus was regenerated (2,235 snippets, 531
  NovaSharp-only) and metadata validation passed.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests,
base `f0b8ce2e`, artifact `artifacts/instruction-deltas-s291.md`):

| Scenario | Baseline quiet median | Candidate quiet median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 12,089,690 | 10,904,556 | **−9.803%** | −9.793% | −0.847% | equal | **IMPROVEMENT** |
| `OneResultCall` | 17,872,863 | 17,414,184 | **−2.566%** | −2.543% | −2.096% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 17,159,355 | 16,917,670 | **−1.408%** | −1.357% | −1.189% | equal | **IMPROVEMENT** |
| `TableGetSet` | 40,506,896 | 37,060,486 | **−8.508%** | −8.500% | −2.217% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed with 0.0000% baseline spread
and at most 0.0049% leave-one-out null spread.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors (54.9 s).
- `./scripts/test/quick.sh --full` — 17,193 passed, 0 failed, 0 skipped.
- Full Lua fixture comparison 5.1–5.5 after adding the fixtures: 5.1
  (1126/236), 5.2 (923/178), 5.3 (1114/292), and 5.5 (1294/314) match
  reference exactly (the new fixture increases each version's match count by
  one); 5.4 reproduces only the two known devcontainer reference artifacts
  (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`,
  `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the unchanged 4-DLL runtime payload; interpreter DLL 891,904 B.
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `check-suppressions.py`, `check-plan-hygiene.py`,
  `check-platform-testhooks.py`, `check-test-finally.py`, and
  `check-temp-path-usage.py` — clean.
- `python3 -m unittest tools.test_lua_fixture_metadata` — 6/6 passed.
- `dotnet tool run csharpier format` on changed files — clean.

## Residual

- Remaining hot helper prologues (`ExecForLoop`, `ExecArgs`,
  `InternalExecCall`, and the inlined table lookup inside `ExecIndex`) are
  tracked in [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438).
- Post-execution flat growth remains tracked in
  [#434](https://github.com/Ambiguous-Interactive/NovaSharp/issues/434), and
  deferred value-stack release before host callbacks in
  [#425](https://github.com/Ambiguous-Interactive/NovaSharp/issues/425).
