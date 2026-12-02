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

No Lua-visible behavior changed. `io.stdin` identity, positioning, and
`io.input()`/`io.output()` defaults are unchanged. The three host streams are
still captured when the io module opens (so mutating `Options.Std*` or swapping
`Script.GlobalOptions.Platform` afterwards does not rebind a handle); only the
buffered `StreamReader`/`StreamWriter` wrappers are created on first reference.
The one known difference is a host that disposes a standard stream after the
script is constructed and before first access: the handle now fails when it is
materialized instead of returning a wrapper that fails on its first read. Both
paths surface a CLR error to the same Lua call.

## Measurements

Live managed bytes (`GCMemoryInfo.HeapSizeBytes - FragmentedBytes`) before and
after creating 16 `new Script(LuaVersion.Lua54, CoreModulePresets.*)` instances,
best of three samples on Linux x64. Baseline is a worktree at `c9a0cd8a`; after
is this branch. The gate now samples 32 scripts on every runner platform:
89,197 B/script on arm64 macOS, 93,897 B on Linux x64, and 84,386 B on
Windows x64 against the 100 KiB budget.

| Preset    | Before         | After          |
| --------- | -------------: | -------------: |
| `None`    | 133,896 B      | 2,800 B        |
| `Default` | 231,292 B      | 83,932 B       |
| `Complete`| **242,496 B**  | **94,072 B**   |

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
  branch reports 94,072 B retained and 165,616 B allocated on Linux x64.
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
The fix snapshots the three resolved streams at `NovaSharpInit` in a per-script
`ConditionalWeakTable` holder (about 376 B/script) and builds only the buffered
wrappers lazily, so the deferred handles bind exactly what the eager
implementation bound. A repeated init replaces the snapshot and clears the
cached handles, matching the eager overwrite behavior.
`StdHandlesBindTheStreamsCapturedAtConstruction` proves the capture timing: it
fails with 0 bytes on a first-access-options variant and passes here. The
review's other nits were applied: the `AdditionalData` getter now reads the
shared cell with `Volatile.Read`, and the retained gate samples 32 scripts
instead of 16. The only remaining observable difference is that the internal
`_STD_*` registry keys appear on first access; they are NovaSharp-private state
rather than Lua's registry contract, and the code remark documents it.

## Verification

- `./scripts/build/quick.sh --all` — clean build, 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,615 passed, 0 failed.
- Focused: `AllocationBaseline` 8/8 (new gate reports 94,072 B),
  `CallbackFunction` 26/26, `IoStdHandleUserData` on all Lua versions.
- Full Lua corpus against reference Lua 5.1–5.5 (2,608 fixtures, 2,153
  extracted snippets):
  - 5.1: 1,050 match / 237 both-error / 0 mismatch
  - 5.2: 840 / 179 / 0
  - 5.3: 1,024 / 293 / 0
  - 5.4: 1,145 / 302 / 2 (pre-existing local-reference
    `OperationsUseVersionedIndexingAndLength` and
    `GenericForClosingValueFollowsLexicalExitOrder` cases; CI builds Lua 5.4
    from source and does not reproduce them, as in sessions 241 and 242)
  - 5.5: 1,198 / 314 / 0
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
