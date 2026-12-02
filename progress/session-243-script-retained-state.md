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
3. The buffered `StreamReader`/`StreamWriter` state behind the three standard
   `io` handles (about 7.3 KiB). The handles are still created when the io
   module opens, but their readers and writers are created by
   `StreamFileUserDataBase` on the first read or write.

No Lua-visible behavior changed. `io.stdin` identity, positioning, and
`io.input()`/`io.output()` defaults are unchanged. The three host streams are
captured and their handles registered when the io module opens, so mutating
`Options.Std*` or swapping `Script.GlobalOptions.Platform` afterwards does not
rebind a handle, `io.stdout ~= nil` still works after a host disposes the
captured stream, and the internal `_STD_*` registry keys appear at the same
time as before. The only remaining difference is the error text when a host
disposes a standard stream and Lua then writes: the deferred writer rejects the
disposed stream when it is created instead of failing inside an already-created
writer.

## Measurements

Live managed bytes (`GCMemoryInfo.HeapSizeBytes - FragmentedBytes`) before and
after creating 16 `new Script(LuaVersion.Lua54, CoreModulePresets.*)` instances,
best of three samples on Linux x64. Baseline is a worktree at `c9a0cd8a`; after
is this branch. The gate now samples 32 scripts on every runner platform:
the gate stays under the 100 KiB budget on arm64 macOS, Linux x64, and
Windows x64; the Linux x64 measurement is 94,824 B.

| Preset    | Before         | After          |
| --------- | -------------: | -------------: |
| `None`    | 133,896 B      | 2,800 B        |
| `Default` | 231,292 B      | 83,932 B       |
| `Complete`| **242,496 B**  | **94,824 B**   |

`GC.GetTotalMemory(forceFullCollection: true)` was not usable for the gate: on
arm64 macOS it tracks the spanned heap range and reported 262,922 B/script for
the same binary that measured 94,072 B on Linux. The live-bytes metric above is
stable across the three CI platforms.

`new Script(Complete)` also stopped allocating and doubling the 16,384-slot
array: construction dropped from 314,796 B to 165,616 B allocated per
operation and from ~211 us to ~160 us per operation. Cold `LoadString` is
unchanged (3,760 B, ~2.5 us per chunk), because compiled chunks share the
script's bytecode buffer.

## Regression coverage

- `AllocationBaselineTUnitTests.ScriptConstructionRetainsLessThanTheA5Budget`
  samples live managed bytes around 32 retained scripts and fails above
  102,400 B/script, and also fails above 200 KiB allocated per construction.
  On `c9a0cd8a` it reports 242,582 B retained and 314,753 B allocated; this
  branch reports 94,824 B retained and 166,858 B allocated on Linux x64.
- `CallbackFunctionTUnitTests.BindToScriptSharesAdditionalDataWrittenAfterBinding`
  proves a write through the unbound callback after a script binding is still
  visible to the bound clone, which is the behavior the lazy shared cell must
  preserve.
- `IoStdHandleUserDataTUnitTests.StdHandlesResolveOnFirstAccess` (all Lua
  versions) references the three handles before any other `io` call and checks
  identity, distinctness, and the `io.input()`/`io.output()` defaults. Its
  extracted fixture `IoStdHandleUserDataTUnitTests/StdHandlesResolveOnFirstAccess.lua`
  returns six `true` values on reference Lua 5.1–5.5.
- `IoStdHandleUserDataTUnitTests.StdHandlesBindTheStreamsCapturedAtConstruction`
  (all Lua versions) mutates `Options.Stdout` after construction and proves the
  first `io.write` still lands in the construction-time stream. It fails on a
  version that resolves options at first access (0 bytes written to the captured
  stream) and passes with the standard-stream snapshot.

## Review hardening

An independent review found that resolving `Options.Std*` and the platform
stream at first access changed *which* stream the handles bind to when a host
mutated options or swapped `Script.GlobalOptions.Platform` after construction.
The fix went through two iterations: first a per-script stream snapshot, then
the committed design, which creates the standard handles (and captures the
streams) during `NovaSharpInit` and defers only their buffered reader/writer to
the first read or write. That keeps handle identity, registry state, and
construction-time stream capture identical while still dropping the buffers.
`StdHandlesBindTheStreamsCapturedAtConstruction` proves the capture timing: it
fails with 0 bytes on a first-access-options variant and passes here.

A second review round showed that deferring the handles themselves broke
`io.stdout ~= nil` after a host disposed the captured stream. The handles are
now created at module open again and only their `StreamReader`/`StreamWriter`
buffers are deferred (`InitializeDeferred` plus lazy factories in
`StreamFileUserDataBase`); `StdHandlesRemainAccessibleAfterHostDisposesStream`
locks that behavior. A third round found that `io.flush()` returned success
without flushing the captured stream while the writer was still deferred, and
that `Setvbuf` did not store its mode before the first write. `Flush` now
flushes the backing stream when no writer exists, `Setvbuf` stores the mode and
applies it to the deferred writer, and both paths are covered by all-version
tests. A fourth round asked for construction-time stream validation and the
eager writer's construction flush: `CreateInputStream`/`CreateOutputStream`
now reject null/unreadable/unwritable streams at the same point the eager
`StreamReader`/`StreamWriter` did. A fifth round showed that a manual
`StreamWriter.Flush()` after each write finalizes the encoder and corrupts
surrogate pairs split across writes. The deferred writer now holds back a
trailing high surrogate itself (across `setvbuf` mode changes too) and flushes
after each write, which preserves the eager handle's two-flush sequence
(construction plus first write) and the encoder state; `setvbuf('no')` flushes
host-buffered output before the first write, and a seek flushes it before
positioning. All paths are covered by all-version tests. The other nits were applied too: the `AdditionalData` getter
reads the shared cell with `Volatile.Read`, and the retained gate samples 32
scripts. The only remaining observable difference is the CLR error text when
writing to a host-disposed standard stream.

## Verification

- `./scripts/build/quick.sh --all` — clean build, 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,670 passed, 0 failed.
- Focused: `AllocationBaseline` 8/8 (new gate reports 94,824 B),
  `CallbackFunction` 26/26, `IoStdHandleUserData` 140/140 and `File` 136/136.
- Full Lua corpus against reference Lua 5.1–5.5 (2,613 fixtures, 2,158
  extracted snippets):
  - 5.1: 1,055 match / 237 both-error / 0 mismatch
  - 5.2: 845 / 179 / 0
  - 5.3: 1,029 / 293 / 0
  - 5.4: 1,150 / 302 / 2 (pre-existing local-reference
    `OperationsUseVersionedIndexingAndLength` and
    `GenericForClosingValueFollowsLexicalExitOrder` cases; CI builds Lua 5.4
    from source and does not reproduce them, as in sessions 241 and 242)
  - 5.5: 1,203 / 314 / 0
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
