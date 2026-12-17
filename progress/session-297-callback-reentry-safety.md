# Session 297 — callback re-entry safety, C-stack guard, and carry-forward of hot helper prologues

Carries forward session 296's stacked VM helper/call-path slice and closes
[#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392) and
[#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393): a
non-callable `__tostring` no longer escapes `pcall`, and recursive synchronous
CLR-to-Lua re-entry (for example `__tostring` via `string.format('%s', self)`)
now raises the reference `C stack overflow` error instead of killing the host
process. Also strips host-only compatibility suffixes from Lua-visible error
values along the touched paths (partial progress on
[#334](https://github.com/Ambiguous-Interactive/NovaSharp/issues/334)) and
files follow-up issues [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445)
and [#446](https://github.com/Ambiguous-Interactive/NovaSharp/issues/446).

## Backlog and CI review

- Open issues: 126 via MCP cursor pagination until `pageInfo.hasNextPage` was
  false (final page under the 100-item page size). No open pull requests or
  draft PRs at session start; `main` CI was green at `54163c78` (Tests,
  CSharpier, Benchmarks, and Pages all `success`).
- Carried forward session 296's staged work as commit `371b207a` on this
  branch after rebuilding and running the full suite. Session 296's progress
  brief and deterministic instruction-count evidence remain in
  `progress/session-296-hot-helper-prologues.md`.
- PR #447 review findings addressed: nested error-handler depth bypass, valid
  bounded callback recursion, protected dispatch message handlers, discarded
  dispatch results, and cleanup ordering on `LeaveProcessor()` exceptions. CI
  failure on Windows Lua 5.3 came from the reference interpreter crashing on
  200-level `string.format`/`gsub` recursion with its 1 MiB stack; those
  fixtures are scoped to Lua 5.4/5.5, while `table.sort` recursion and the
  bounded `gsub` case remain five-version fixtures.

## Change — session 296 carry-forward

- Session 296 commit `371b207a` contains the previously staged hot-helper
  prologue, call-path copy, startup registration, `InstructionFieldUsage`,
  and dispatch-fold coverage work described in its own brief.

## Change — callback re-entry safety

- `Script.GetCallableMetamethodOrThrow` and the span/parameter `CallValues`
  non-callable paths now raise `ScriptRuntimeException.AttemptToCallNonFunc`
  (`attempt to call a <type> value`) instead of `ArgumentException`; the
  binding/validation path (`ValidateCompiledScriptTarget`) still translates to
  `ArgumentException` for the existing host binding contract. Updated affected
  tests and XML documentation.
- `InternalCheckForTailRequests` now restores the value stack and routes a
  protected tail-call dispatch failure through the request's error handler when
  no callee frame owns it yet, applies any before-unwind message handler, and
  honors `discardResult` so discarded `pcall(tostring, bad)` calls cannot leak
  value-stack slots. `pcall(tostring, bad)` and
  `xpcall(tostring, handler, bad)` now match reference Lua.
- Synchronous CLR-to-Lua entries (`Processor.Call`, `CallChunkCore`, and
  `ResumeCoroutine`) share a thread-wide depth counter so nested `Script`
  instances cannot bypass the ceiling. The measured ceiling is 23 (24 while an
  error message handler reserves one callback slot), chosen to fit a 1 MiB
  thread stack (Unity's main thread) across recursive `string.format`,
  `table.sort`, `gsub`, and `xpcall` re-entry while preserving the 17-module
  `require` chain. Depth resets in a nested `finally` even when processor
  cleanup throws. Error message handlers reuse a single failing entry's slot
  at most once and may make one reserved Lua callback, so nested xpcall
  handlers cannot bypass the ceiling while a message handler can still run a
  small guarded callback. The ceiling failure raises
  `ScriptRuntimeException.CStackOverflow()` (`C stack overflow`, not
  source-decorated).
- Reduced per-entry managed stack cost so the ceiling could move from 18 to
  23: `LuaStringFormat` conversion/check helpers and fixed-argument callback
  dispatch no longer inline their full branch frames, and compatibility
  context appending moved to the outer `Processor.Call`/`CallChunkCore`
  boundary with filtered per-entry catches. Compatibility-callback exception
  catches in `InternalExecCall` filter on a pending resume abort instead of
  catching every error. Lua-visible error values use
  `InterpreterException.LuaDecoratedMessage` (`ScriptRuntimeException.GetErrorObject`,
  `LoadModule` syntax errors, and debugger watch errors), removing host-only
  `[compatibility: ...]` suffixes from `pcall`/`xpcall` results and nested load
  errors.

## Coverage

- New `CallbackReentryTUnitTests` plus eight fixtures:
  - `NonCallableMetamethodsAreCatchable.lua` — `pcall(tostring, ...)` and
    Lua 5.2+ `pcall(string.format, '%s', ...)` with non-callable `__tostring`,
    including the Lua 5.1 string-error contract.
  - `RecursiveSortReentryRaisesCStackOverflow.lua` — recursive `table.sort`
    comparator re-entry raises catchable `C stack overflow` on 5.1–5.5.
  - `RecursiveStringReentryRaisesCStackOverflow.lua` — recursive `__tostring`
    via `string.format('%s', self)` and recursive `string.gsub` replacement on
    5.4–5.5 (reference 5.2/5.3 builds crash on 1 MiB stacks at 200 C calls).
  - `XpcallMessageHandlerSeesCStackOverflow.lua` — live xpcall message handler
    runs before unwind and sees `C stack overflow` on 5.1–5.5.
  - `XpcallMessageHandlerSeesTostringDispatchError.lua` — protected tail-call
    dispatch failure runs the request's message handler on 5.2–5.5.
  - `XpcallHandlerCallbackReserve.lua` — an overflow message handler can still
    run a `string.gsub` replacement callback and return its result on 5.1–5.5.
  - `NestedXpcallHandlerRespectsCStackCeiling.lua` — nested handler recursion
    stays bounded and matches reference `false|false` on 5.1–5.5.
  - `BoundedGsubReentryCompletes.lua` — 20 nested `string.gsub` replacement
    callbacks complete on 5.1–5.5.
  - `DiscardedPcallDispatchFailuresDoNotLeakValueStack` loops 500 discarded
    `pcall(tostring, bad)` calls and asserts no value-stack drift.
  - `CallsAcrossScriptInstancesShareReentryCeiling` verifies nested `Script`
    instances share the thread-wide ceiling and a later fresh script runs.
  - `RecursiveReentryFitsOneMiBBoundedThreadStack` runs the recursive
    `string.format`, `table.sort`, `xpcall`, and nested-handler fixtures on a
    1 MiB worker thread.
- Updated `ScriptCall`/`ScriptLoad` tests to the Lua runtime error contract for
  non-callable values and the translated binding contract.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 17,425 passed, 0 failed, 0 skipped.
- Lua fixture comparison 5.1–5.5 after review fixes and fixture split: 5.1
  (1,134 match / 236 both-error), 5.2 (932 / 178), 5.3 (1,123 / 292), and 5.5
  (1,304 / 314) match reference exactly with zero mismatches or ratchet
  changes. 5.4 reproduces only the two known devcontainer reference artifacts
  (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
  and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,238
  snippets, 533 NovaSharp-only, 1,705 comparable; `python3
  tools/test_lua_fixture_metadata.py` — 6/6 passed.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the unchanged 4-DLL runtime payload.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- `git diff --check` — clean.

## Residual

- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445): reduce
  synchronous CLR-to-Lua re-entry frame cost further and align the global
  ceiling with `LoadModule.MaxRequireDepth`/Unity stack measurements; the
  reviewed ceiling is now 24 and bounded gsub recursion depth 20 passes.
- [#446](https://github.com/Ambiguous-Interactive/NovaSharp/issues/446):
  Lua 5.1 callback argument errors reached through `pcall` use explicit library
  names (`format`, `tostring`) where reference uses `?`.
- [#334](https://github.com/Ambiguous-Interactive/NovaSharp/issues/334):
  `=` chunk names and `[clr]` level-2 prefix items remain open; the
  compatibility-suffix portion was advanced on the Lua-visible error and
  nested-load paths touched here. Nested-rethrow clones still copy the
  host-facing decorated message.
- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) and
  [#434](https://github.com/Ambiguous-Interactive/NovaSharp/issues/434):
  remaining A5 probes/flat growth remain open.
