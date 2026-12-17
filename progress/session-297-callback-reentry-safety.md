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
  no callee frame owns it yet, so `pcall(tostring, badValue)` catches a
  non-callable `__tostring`.
- Synchronous CLR-to-Lua entries (`Processor.Call`, `CallChunkCore`, and
  `ResumeCoroutine`) share a root-processor depth counter with a measured
  ceiling of 18, chosen to fit a 1 MiB thread stack (Unity's main thread) while
  preserving the 17-module `require` chain. Depth is reset in `finally` on all
  paths. The ceiling failure raises `ScriptRuntimeException.CStackOverflow()`
  (`C stack overflow`, not source-decorated), and xpcall/error-message handlers
  reuse the failing entry's slot so reference before-unwind handler behavior is
  preserved.
- Lua-visible error values now use `InterpreterException.LuaDecoratedMessage`
  (`ScriptRuntimeException.GetErrorObject`, `LoadModule` syntax errors, and
  debugger watch errors), removing host-only `[compatibility: ...]` suffixes
  from `pcall`/`xpcall` results and nested load errors.

## Coverage

- New `CallbackReentryTUnitTests` plus fixtures:
  - `NonCallableMetamethodsAreCatchable.lua` — `pcall(tostring, ...)` and
    Lua 5.2+ `pcall(string.format, '%s', ...)` with non-callable `__tostring`,
    including the Lua 5.1 string-error contract.
  - `RecursiveReentryRaisesCStackOverflow.lua` — recursive `__tostring` via
    `string.format('%s', self)`, recursive `table.sort` comparator, and
    recursive `string.gsub` replacement all return catchable
    `C stack overflow` on 5.1–5.5 (the 5.1 format branch checks its string-error
    contract).
  - `XpcallMessageHandlerSeesCStackOverflow.lua` — live message handler runs
    before unwind and sees `C stack overflow` on 5.2–5.5.
  - `RecursiveReentryFitsOneMiBBoundedThreadStack` runs the recursive fixture on
    a 1 MiB worker thread and verifies the catchable error and continued
    execution.
- Updated `ScriptCall`/`ScriptLoad` tests to the Lua runtime error contract for
  non-callable values and the translated binding contract.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 17,397 passed, 0 failed, 0 skipped.
  Focused final `CallbackReentryTUnitTests` run after the last test cleanup:
  15 passed.
- Lua fixture comparison 5.1–5.5 after adding the three callback re-entry
  fixtures: 5.1 (1,131 match / 236 both-error), 5.2 (929 / 178), 5.3 (1,120 /
  292), and 5.5 (1,300 / 314) match reference exactly with zero mismatches or
  ratchet changes. 5.4 reproduces only the two known devcontainer reference
  artifacts (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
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
  synchronous CLR-to-Lua re-entry frame cost and align the global ceiling with
  `LoadModule.MaxRequireDepth`/Unity stack measurements.
- [#446](https://github.com/Ambiguous-Interactive/NovaSharp/issues/446):
  Lua 5.1 callback argument errors reached through `pcall` use explicit library
  names (`format`, `tostring`) where reference uses `?`.
- [#334](https://github.com/Ambiguous-Interactive/NovaSharp/issues/334):
  `=` chunk names and `[clr]` level-2 prefix items remain open; the
  compatibility-suffix portion was advanced on the Lua-visible error and
  nested-load paths touched here.
- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) and
  [#434](https://github.com/Ambiguous-Interactive/NovaSharp/issues/434):
  remaining A5 probes/flat growth remain open.
