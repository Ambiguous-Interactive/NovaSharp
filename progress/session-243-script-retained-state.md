# Session 243 — script-construction retained state below the A5 gate

Issue: [#281](https://github.com/Ambiguous-Interactive/NovaSharp/issues/281) (Phase A5
follow-up to [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)).

## Issue inventory and main baseline

`gh api .../issues?state=open&per_page=50&page=1..3` returned 50 + 21 + 0 non-PR
issues, so the 71-issue inventory is pagination-exhausted (page 3 is empty).
`gh pr list --state open` returned `[]`, so there was no in-progress PR to carry
forward. The latest `main` commit `c9a0cd8a` was green for Tests, CSharpifier,
Benchmarks, Pages, and the dependency lanes.

Gameplay-impact ranking keeps Lua-visible semantics first, then the A5 lifecycle
gates (#108/#281), then the quality-platform follow-ups (#271/#259/#261). #281
was the highest-impact measurable slice: every live `Script` retained 242,496 B,
more than twice the 100 KiB exit target, and most of it was a single pre-sized
array that no script uses.

## Slice

Remove the three retained owners that dominated `new Script()`:

1. `LoopTracker.Loops` pre-sized 16,384 `ILoop` slots (131,072 B) per
   `ByteCode`. Nesting depth is tiny for real chunks; the stack now starts empty
   and grows geometrically.
2. One `CallbackFunction.SharedState` cell per registered callback (8,784 B for
   `CoreModulePresets.Complete`). The cell is now created on first
   `AdditionalData` write or first script binding; binding promotes the
   unbound callback to a cell first, so additional data still stays shared in
   both directions.
3. Three eagerly created standard `io` file handles (7,872 B, mostly the
   buffered `StreamReader`/`StreamWriter` state). `io.stdin`, `io.stdout`, and
   `io.stderr` are now materialized by the existing `io` `__index` path on first
   access, using the script's current standard-stream options.

No Lua-visible behavior changed. `io.stdin` identity, spacing, and defaults are
unchanged; the handles are simply created at first reference instead of during
module registration.

## Measurements

`GC.GetTotalMemory(forceFullCollection: true)` before and after creating 16
`new Script(LuaVersion.Lua54, CoreModulePresets.*)` instances, best of three
samples. Baseline is a worktree at `c9a0cd8a`; after is this branch. Same
machine, same .NET 8 runtime.

| Preset    | Before         | After          |
| --------- | -------------: | -------------: |
| `None`    | 133,896 B      | 2,800 B        |
| `Default` | 231,292 B      | 83,932 B       |
| `Complete`| **242,496 B**  | **93,696 B**   |

`new Script(Complete)` also stopped allocating and doubling the 16,384-slot
array: construction dropped from 314,796 B to 165,237 B allocated per
operation and from ~211 us to ~160 us per operation. Cold `LoadString` is
unchanged (3,760 B, ~2.5 us per chunk), because compiled chunks share the
script's bytecode buffer.

## Regression coverage

- `AllocationBaselineTUnitTests.ScriptConstructionRetainsLessThanTheA5Budget`
  samples the managed heap around 16 retained scripts and fails above
  102,400 B/script. It reports 242,496 on `c9a0cd8a` and 93,696 on this branch.
- `CallbackFunctionTUnitTests.BindToScriptSharesAdditionalDataWrittenAfterBinding`
  proves a write through the unbound callback after a script binding is still
  visible to the bound clone, which is the behavior the lazy shared cell must
  preserve.
- `IoStdHandleUserDataTUnitTests.StdHandlesResolveOnFirstAccess` (all Lua
  versions) references the three handles before any other `io` call and checks
  identity, distinctness, and the `io.input()`/`io.output()` defaults. Its
  extracted fixture `IoStdHandleUserDataTUnitTests/StdHandlesResolveOnFirstAccess.lua`
  returns six `true` values on reference Lua 5.1–5.5.

## Verification

- `./scripts/build/quick.sh --all` — clean build, 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,615 passed, 0 failed.
- Focused: `AllocationBaseline` 8/8 (new gate reports 93,696 B),
  `CallbackFunction` 26/26, `IoStdHandleUserData` on all Lua versions.
- Full Lua corpus against reference Lua 5.1–5.5 (2,607 fixtures, 2,152
  extracted snippets):
  - 5.1: 1,049 match / 237 both-error / 0 mismatch
  - 5.2: 839 / 179 / 0
  - 5.3: 1,023 / 293 / 0
  - 5.4: 1,144 / 302 / 2 (pre-existing local-reference
    `OperationsUseVersionedIndexingAndLength` and
    `GenericForClosingValueFollowsLexicalExitOrder` cases; CI builds Lua 5.4
    from source and does not reproduce them, as in sessions 241 and 242)
  - 5.5: 1,197 / 314 / 0
- `bash scripts/packaging/build-unity-package.sh` — the netstandard2.1 Unity
  package builds.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean (12
  allowlisted).
- `python3 scripts/lint/check-suppressions.py` — clean.
- `python3 tools/test_lua_fixture_metadata.py` — 6/6 passed.
- `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `dotnet tool run csharpier check .` — clean.

## Follow-ups

- The extractor misread the literal `'userdata'` inside a comparable fixture as
  an injected variable and marked the first draft `novasharp-only`, and it
  silently skipped the raw-string `DoString` snippet before the verbatim-string
  rewrite. Both are concrete reproducers for
  [#99](https://github.com/Ambiguous-Interactive/NovaSharp/issues/99) and
  [#266](https://github.com/Ambiguous-Interactive/NovaSharp/issues/266).
- `require` is still compiled from an 822 B Lua wrapper into the shared script
  bytecode at construction (93 instructions, ~10 KiB retained). Converting it
  to a native callback would remove that chunk; it is intentionally left out of
  this slice because reference Lua exposes `require` as a C function with
  different `debug.getinfo`/`setfenv` behavior, which needs its own parity
  study. Tracked as
  [#286](https://github.com/Ambiguous-Interactive/NovaSharp/issues/286).
- [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) still
  carries the remaining CoreLib argument-view registrations and hot
  call/return work.
