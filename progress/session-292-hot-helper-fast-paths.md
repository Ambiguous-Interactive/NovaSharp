# Session 292 — hot helper fast paths, table writes, and startup registration

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and trims the remaining helper frame/prologue costs tracked by
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438). No
Lua-visible behavior, bytecode format, public API, or Unity payload surface
changed.

## Backlog and CI review

- Open issues: 129 across three cursor pages (50 + 50 + 29; a fourth page
  returned 0, so pagination is exhausted). No open pull requests. `main` CI was
  green at `b04a60ce` (CSharpier, Tests, Benchmarks, Pages; the latest
  Instruction Count run at `f0b8ce2e` passed and the nightly schedule owns that
  lane).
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

## Investigation

The saved-arm callgrind profile after session 291 showed four remaining cost
centers in the four deterministic scenarios:

- `ExecArgs` kept its entire varargs/tuple-expansion body in one 4 KB method
  with a 440-byte zeroed frame, so every function call paid stack-clear and
  spill overhead even on the direct scalar-argument path.
- Plain `OpCode.Index`/`IndexSet` handled all forms (`HasValue`, `IndexN`,
  `IndexL`, tuples, metamethods) in one frame and re-ran `TryRawGetValue` /
  `GetIntegralKey` / `TryRawGet` calls for every integer table access; table
  writes also paid `OnEntryWritten`'s constructor/nil/tracker branches and
  `SyncTrackedMemory` call on every existing integer update. Miss paths still
  repeated the raw table probe when delegating to the generic handlers.
- Direct CLR callbacks reached through `InternalExecCallLuaNoTail` went
  through the generic `InternalExecCall` path, paying its large frame and
  tail-call/sandbox bookkeeping despite the Lua no-tail call site always using
  the default flags and no handlers.
- First-engine module registration spent ~1.0M instructions in
  `SelectPreferredBuiltInModuleMethods`, repeatedly reading attributes and
  normalizing method names inside its nested scan.

## Change

- `ExecArgs` keeps the direct scalar fast path and delegates varargs/trailing
  tuple/void binding to a non-inlined `ExecArgsSlow`.
- `ExecIndexBasic` / `ExecIndexSetBasic` specialize plain `OpCode.Index` and
  `OpCode.IndexSet`: they inspect the value stack with `Peek`, perform the raw
  table read/update for scalar string/integer keys, and on a miss hand off to
  non-inlined `ExecIndexBasicSlow`/`ExecIndexSetBasicSlow` helpers with
  `skipTableLookup` so the raw probe and constant string hash are not repeated.
  Integer keys outside the `1..int.MaxValue` array range stay unprobed and
  take the slow path with `skipTableLookup: false`. `ExecIndexSetBasic` keeps
  the `NumVal`/`NumVal2` value-selection offset and removes the consumed
  base/index slots only after a successful update.
- `Table` checks the owner's current `AllocationTracker` for tracked memory
  synchronization, `OnEntryWritten` has a fast path for ordinary non-nil writes
  that skips constructor/nil/collection bookkeeping, `TrySetExistingIntegerValue`
  handles the VM's existing integer update path (including ownership validation
  and length-cache invalidation), `NeedsOwnershipCheck` short-circuits scalar
  values, and `TryRawGetValue`/`GetIntegralKey`/`TryRawGet` avoid redundant
  numeric conversions and calls. `TableStorage.TrySetIntExisting` and
  `FastStack.RemoveLast` are inlined at their hot call sites.
- `InternalExecCallLuaNoTail` routes direct CLR callbacks to a non-inlined
  `InternalExecCallClrFast` with the same default frame, sandbox depth check,
  yield validation, resume-abort handling, and tail-request result processing
  as the generic path.
- `SelectPreferredBuiltInModuleMethods` precomputes per-method callback
  eligibility, module name variants, and compatibility once per reflection scan
  instead of repeating them for every candidate pair.
- Added `HotPathHelpersMatchAcrossDispatchModes` with its five-version fixture
  covering argument binding/varargs/tuple expansion, CLR callbacks and
  coroutines, literal and dynamic-key table read/write fast paths, computed-key
  missing reads, metatable fallback, constructor/nil writes, and global
  lookup/assignment through the plain, sandbox-instrumented, and
  stepping-debugger loops. Added
  `ExistingIntegerEntryUpdateRejectsForeignScriptResource` with a
  version-independent integer-subtype dynamic key (`#'a'`) and its
  NovaSharp-only fixture pinning the integer fast-path ownership check. The
  corpus was regenerated (2,237 snippets, 533 NovaSharp-only, 1,704 comparable)
  and metadata validation passed.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests,
base `b04a60ce`, artifact `artifacts/instruction-deltas-s292.md`):

| Scenario | Baseline quiet median | Candidate quiet median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 11,038,472 | 10,208,046 | **−7.523%** | −7.509% | −1.472% | equal | **IMPROVEMENT** |
| `OneResultCall` | 17,506,185 | 16,322,954 | **−6.759%** | −6.667% | −1.914% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 16,975,499 | 15,021,956 | **−11.508%** | −11.179% | −1.951% | equal | **IMPROVEMENT** |
| `TableGetSet` | 37,575,706 | 31,061,668 | **−17.336%** | −17.331% | −2.370% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed with 0.0000% baseline
spread and at most 0.0052% leave-one-out null spread.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 17,208 passed, 0 failed, 0 skipped.
- Focused classes `ModuleRegister`, `ProcessorIndexing`,
  `CompilerDispatchFolding`, `TableTUnitTests` — all passed.
- Full Lua fixture comparison 5.1–5.5 after adding the comparable fixture: 5.1
  (1127/236), 5.2 (924/178), 5.3 (1115/292), and 5.5 (1295/314) match reference
  exactly (each version's match count increases by one); 5.4 reproduces only the
  two known devcontainer reference artifacts
  (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`,
  `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the unchanged 4-DLL runtime payload; interpreter DLL 894,464 B.
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `check-suppressions.py`, `check-plan-hygiene.py`,
  `check-platform-testhooks.py`, `check-test-finally.py`,
  `check-temp-path-usage.py`, `test_lua_corpus_extractor_v2.py`,
  `tools.test_lua_fixture_metadata`, and
  `tools/DocumentationAudit/documentation_audit.py --write-log` — clean.
- `dotnet tool run csharpier format` on changed files — clean.

## Residual

- Remaining hot helper work stays in
  [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438):
  `ExecForLoop` prologue/scope-clear tuning, arithmetic slow-path extraction
  for `Sub`/`Mul`/`Mod`/`Div`/`FloorDiv`/`Power`, comparisons/bitwise/negation,
  and the flat-fetch/opcode-switch candidates.
- Post-execution flat growth remains in
  [#434](https://github.com/Ambiguous-Interactive/NovaSharp/issues/434) and
  deferred value-stack release before host callbacks in
  [#425](https://github.com/Ambiguous-Interactive/NovaSharp/issues/425).
