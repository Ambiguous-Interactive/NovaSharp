# Session 314 — host entry frames, startup registration, and error-unwind handling

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)),
the hot-helper work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438), and the
synchronous re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 124 across three GraphQL cursor pages (50 + 50 + 24; the
  final page reported `hasNextPage: false`, matching the API total). No open or
  draft pull requests. `main` CI at `1bc04266` was green for Tests, Benchmarks,
  CSharpier, and Pages.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#322` backward-goto close ordering, `#365`–`#381` io/string edge
  cases) and the blocked Unity Mono/IL2CPP execution evidence in `#294`. This
  slice takes the active A5 host-entry, frame-reset, and startup-registration
  work named in `PLAN.md`.

## Change

- **Plain/heavy loop split without a second plain frame.** `ProcessingLoop`
  routes the common no-sandbox/no-auto-yield/no-debugger entry directly through
  `RunPlainDispatchLoop`, and the interpreter exception unwind moved to
  non-inlined `HandleInterpreterException`. Debugger handoff resumes through
  `ProcessingLoopAfterDebuggerAttached` with the plain path's original budget
  flags instead of rebuilding a full `ProcessingLoopCore` frame. This removes
  most of the zeroed `ProcessingLoopCore` catch-local frame from host calls and
  coroutine resumes while preserving error-handler resume and close-unwind
  behavior.
- **Host-entry bookkeeping trimming.** `EnterSynchronousEntry` returns the
  outermost flag so `CallCore`/`CallChunkCore` do not read the thread-static
  depth twice; `PerformanceStatistics.StartStopwatch` is gated on `Enabled`;
  `EnterProcessor` keeps the `AcquireCallFrameCache` trimming spin path non-inlined;
  `LeaveProcessor` skips the borrowed-tuple clear callback when no borrowed buffers
  exist. `GetOwnerScript` splits its
  scalar fast path from tuple traversal and inlines the fast path;
  `ToDynValueAfterOwnerChecked` is inlineable. `LuaValue.AsInteger` returns
  integer payloads directly and keeps float conversion, negative zero, and
  error construction in a non-inlined `AsIntegerSlow`.
- **Frame reset hot path.** `CallStackItem.Reset` clears the first local slot
  without a loop bounds check and moves oversized-local-scope return and
  close-collection pooling to non-inlined cold helpers.
- **Startup module registration.** `SelectPreferredBuiltInModuleMethods` groups
  callbacks by method name with a dictionary/previous-index chain, precomputes
  argument-view/legacy kinds once, and avoids rescanning unrelated methods;
  `GetModuleNameVariants` returns the common lowercase-explicit-name/Pascal-case
  member pair without repeated normalization/substring work. Built-in alias
  sets are unchanged.
- **Coverage.** Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/HotEntryFrameResetAndErrorUnwindMatchAcrossDispatchModes.lua`
  and C# coverage across plain, sandbox-instrumented, and stepping-debugger
  dispatch loops (oversized local-scope frames, pcall/xpcall handlers and
  handler errors, coroutine error/dead-resume unwinds, and Lua 5.4+ to-be-closed
  collection cleanup). Added NovaSharp-only fixture
  `CompilerDispatchFoldingTUnitTests/HotHostEntryAndModuleAliases.lua` plus the
  matching test for nested host round-trips, facade error wrapping, module alias
  sets across the name-variant fast path, `AsInteger` conversion edges,
  negative zero, and cross-script ownership rejection. Added NovaSharp-only
  fixture `CompilerDispatchFoldingTUnitTests/DebuggerHandoffSignalsSingleRuntimeException.lua`
  and test pinning a single debugger exception notification when a host callback
  attaches a debugger before an uncaught runtime error; the handoff call now sits
  outside the plain loop's catch block so the instrumented loop owns its unwind
  and does not report the same exception twice. The `GetModuleNameVariants` fast
  path also rejects digit-to-letter transitions so word-start aliases (for
  example `foo2bar` → `foo2Bar`) still fall through to normalization, with a
  `ModuleRegisterTUnitTests.RegisterModuleTypePreservesDigitWordAliases` parity
  test. Corpus metadata validated.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests,
base `1bc04266`, artifact `artifacts/instruction-deltas-s314.md`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 7,927,030 | 7,721,857 | **−2.588%** | −2.605% | −1.146% | equal | **IMPROVEMENT** |
| `OneResultCall` | 12,134,224 | 11,050,283 | **−8.933%** | −8.927% | −1.576% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 11,175,762 | 10,431,120 | **−6.663%** | −6.675% | −1.362% | equal | **IMPROVEMENT** |
| `TableGetSet` | 23,513,374 | 23,253,217 | **−1.106%** | −1.097% | −1.490% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed with 0.0000% baseline spread
and at most 0.0023% leave-one-out null spread. The largest quiet wins include
`ProcessingLoopCore` (−467k OneResultCall/CoroutineResume),
`SelectPreferredBuiltInModuleMethods` (−98k all scenarios), `GetOwnerScript`
(−172k OneResultCall), `ToDynValueAfterOwnerChecked` (−131k), and `AsInteger`
(−119k OneResultCall/CoroutineResume).

Same-host stack probe (`StackProbe`, tiering/PGO off, 1 MiB worker): synchronous
CLR-to-Lua re-entry cost dropped from 4,368→4,016 B/level for `string.gsub`
(−8.1%), 4,592→4,240 B/level for `string.format('%s', self)` via `__tostring`
(−7.7%), and 4,912→4,560 B/level for `table.sort` (−7.2%). The shared ceiling
stays 32/31 for Unity/Mono/macOS margin; Unity Mono/IL2CPP measurements remain
blocked on [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full -c CompilerDispatchFolding` — 120 passed.
- `./scripts/test/quick.sh --full -c ModuleRegister` — 73 passed.
- `./scripts/test/quick.sh --no-build` — 16,283 passed, 0 failed, 0 skipped.
- Full Lua fixture comparisons after the fixture additions:
  - Lua 5.1 — 1,142 match / 0 mismatch / 170 both-error.
  - Lua 5.2 — 941 match / 0 mismatch / 131 both-error.
  - Lua 5.3 — 1,132 match / 0 mismatch / 245 both-error.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,262 match / 2 known
    devcontainer reference artifacts / 255 both-error
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests.GenericForClosingValueFollowsLexicalExitOrder.lua`).
  - Lua 5.5 — 1,315 match / 0 mismatch / 267 both-error.
- `python3 tools/lua_error_ratchet.py` against the five comparison reports —
  0 new, 0 changed, 0 missing (10 stale baseline entries removed).
- Added comparable fixture verified directly against reference `lua5.1`–`lua5.5`
  (both common and 5.4+ output); NovaSharp-only host/alias fixture validated by
  its C# test.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  four-DLL runtime payload (Unsafe, Infrastructure, Interpreter, ZString).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074
  snippets (438 NovaSharp-only, 1,636 comparable);
  `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `check-plan-hygiene.py`, `check-suppressions.py`,
  `check-platform-testhooks.py`, `check-test-finally.py`,
  `check-temp-path-usage.py`, `check-tunit-version-coverage.py`,
  `check-tooling-consistency.py`, and naming/namespace/spelling/branding audits
  — clean.
- `dotnet tool run csharpier format` / `check` on changed C# files — clean.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed; refreshed
  `docs/audits/documentation_audit.log`.

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for `ExecForLoop`/`ExecArgs`/`InternalExecCall` frame probes and
  flat-fetch/opcode-switch probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP synchronous re-entry stack measurements.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
