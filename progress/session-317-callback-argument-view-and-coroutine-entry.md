# Session 317 — span-backed callback argument views and lean coroutine entry frames

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)),
the remaining callback `InternalExecCall` frame work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438), and the
synchronous CLR-to-Lua re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 125 across paginated REST responses (`per_page=50`,
  pages 1–3 = 50 + 50 + 25, page 4 empty, so pagination is exhausted). No open
  or draft pull requests. `main` CI at `791966a4` was green for Tests,
  Benchmarks, CSharpier, and Pages.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#322` backward-goto close ordering, `#365`–`#381` io/string
  edge cases) and the blocked Unity Mono/IL2CPP execution evidence in `#294`.
  This slice takes the active A5 coroutine/callback entry lane while shrinking
  managed callback stack frames and preserving the four-DLL UPM payload.

## Change

- **One span-backed argument representation.** `CallbackArgumentsView` no
  longer embeds seven fixed `LuaValue` fields or a `SourceFixed` constructor
  family. Fixed-arity callback invocations now create a stack-local
  `CallArguments1`–`CallArguments7` carrier and pass its contiguous span through
  the same span path used by VM stack arguments. `CallbackFunction` fixed
  overloads, `ScriptExecutionContext.Call`, and `Processor` share the carriers,
  removing a 168-byte field block from every callback view and one duplicate
  argument-source switch from indexed access. Fixed argument callbacks now
  expose a contiguous span through `TryGetSpan` while the callback is active
  (test updated to pin the span shape rather than the old non-span fallback).
- **Stack callback entry validation and view construction.** The `FastStack`
  overloads of `CallbackFunction.InvokeArgumentViewStack` validate through the
  single `TryGetSpan` check before falling back to the list overload instead of
  repeating range validation, preserve error ordering, and build the callback
  view directly from the contiguous span. `CallbackArgumentsView.TryGetSpan`
  skips normalization scans for the common single scalar and zero-argument
  views.
- **Coroutine entry path.** `PushResumeArguments` keeps zero/one-argument
  suspension resumption inline and moves multi-argument tuple borrowing to a
  non-inlined helper; `EnterSynchronousEntry` inlines its increment path and
  moves the ceiling exception out of line; `ResumeCoroutineCore` now inlines
  the tiny `CompleteResume` classification while the yield and finished paths
  remain separate non-inlined helpers. The yield reload only clears previously
  occupied slots when the processor-owned request was not already released, and
  `_lastCloseError` resets with `default` instead of copying `LuaValue.Nil`
  through the write-barrier helper.
- **Lean CLR callback frame reset.** `InternalExecCallClrFast` and
  `InternalExecTailCallClrFast` return frames through
  `ReturnClrFastCallFrame`, which clears only the fields those paths write via
  `CallStackItem.ResetCallbackFrame` instead of running the full local-scope and
  close-collection reset. The full reset remains on Lua-local frames.
- **Coverage.** Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/CallbackArgumentViewsAndCoroutineEntryMatchAcrossDispatchModes.lua`
  and matching C# test covering coroutine yield/resume arities zero through
  seven, trailing tuple and void expansion, shrink/grow reuse, values delivered
  into suspended coroutines (worker entry/exit entries are captured before
  outer log appends, so they remain observable), callback `string.gsub`
  re-entry, fixed and method callback calls across plain,
  sandbox-instrumented, and stepping-debugger dispatch modes. Updated fixed
  argument-view span expectation coverage after the representation change,
  migrated `CallbackArgumentsSpanTUnitTests` fixed-argument construction to the
  span path, and removed the now-unused `ValidateStackRange(FastStack)` helper.

## Unity re-entry stack check

Same-host `scratch/StackProbe` measurement with tiering and PGO disabled against
the saved base arm versus this candidate (1 MiB-safe ceiling remains 32):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 3,312 | 3,168 | **−144 (−4.3%)** |
| `string.format('%s', self)` via `__tostring` | 3,312 | 3,168 | **−144 (−4.3%)** |
| `table.sort` comparator callback | 5,056 | 4,912 | **−144 (−4.3%)** |

Unity Mono/IL2CPP stack measurements remain blocked on
[#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --arms
/tmp/opencode/arms-317 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-profiles-s317 --output artifacts/instruction-deltas-s317.md
--enforce`; identical output digests, base `791966a4`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 7,289,864 | 7,289,475 | −0.005% | −0.026% | +0.011% | 0.0000% | 0.0005% | 0.090% | equal | **PASS** |
| `OneResultCall` | 10,426,850 | 10,402,263 | −0.236% | −0.243% | −0.437% | 0.0000% | 0.0010% | 0.031% | equal | **PASS** |
| `CoroutineResume` | 9,673,203 | 9,111,935 | **−5.802%** | −5.798% | −0.240% | 0.0000% | 0.0019% | 0.036% | equal | **IMPROVEMENT** |
| `TableGetSet` | 22,209,400 | 22,208,074 | −0.006% | −0.005% | +0.320% | 0.0000% | 0.0014% | 0.018% | equal | **PASS** |

All quiet, total, native, and digest gates passed. Main `CoroutineResume`
reductions: `CompleteResume` split into `CompleteYieldResume` plus inlined
classification (net −65,552), `PushResumeArguments` inline zero/one fast paths
(−196,608 with `ResumeCoroutineCore` +184,343), callback argument-view
construction/validation (`InvokeArgumentViewStack` −139,298), full
`CallStackItem.Reset` replaced by lean callback-frame reset (−180,268, with
`InternalExecCallClrFast` +24,582), `YieldRequest.Load` fast path (−65,552),
`EnterSynchronousEntry` inlining (−106,551 plus `CallCore` +81,920), and
callback view construction/validation. `OneResultCall` also saved 24,587 net
through the synchronous-entry inline and view changes.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,319 passed, 0 failed, 0 skipped.
- Focused suites: `CompilerDispatchFolding` (145), `CallbackArgumentsSpan`
  (69), `CallbackFunction` (30), `FiveDynValueCallExecutesCallbackView` (5).
- Full Lua fixture comparisons after adding the fixture:
  - Lua 5.1 — 1,145 match / 0 mismatch / 170 both-error.
  - Lua 5.2 — 944 match / 0 mismatch / 131 both-error.
  - Lua 5.3 — 1,135 match / 0 mismatch / 245 both-error.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,265 match / 2 known devcontainer
    reference artifacts / 255 both-error
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`).
  - Lua 5.5 — 1,318 match / 0 mismatch / 267 both-error.
- `python3 tools/lua_error_ratchet.py` against the five comparison reports —
  0 new, 0 changed, 0 missing (10 removed stale baseline entries allowed).
- New fixture executed directly with reference `lua5.1`–`lua5.5` — all printed
  and returned the identical summary.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074
  snippets (438 NovaSharp-only, 1,636 comparable);
  `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  four-DLL runtime payload (Unsafe, Infrastructure, Interpreter, ZString).
- `dotnet tool run csharpier check` on changed C# files — clean.
- `python3 scripts/lint/check-plan-hygiene.py`,
  `check-vm-hotpath-allocations.py`, `check-suppressions.py`,
  `check-platform-testhooks.py`, `check-test-finally.py`,
  `check-temp-path-usage.py`, `check-tunit-version-coverage.py` (exit 0),
  `check-tooling-consistency.py`, `test_plan_hygiene.py`, skill indexer, and
  Markdown links — clean.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- First adversarial review found the new fixture overwrote worker entry
  observations due to evaluating `log[#log + 1]` before `coroutine.resume` and
  flagged the dead `ValidateStackRange(FastStack)` overload; both were fixed,
  the expected output was regenerated from reference Lua 5.1–5.5, and the
  instruction-count and review gates were rerun on the final revision.

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for opcode-switch and remaining generic `InternalExecCall` frame probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP re-entry stack measurements; the x86-64 callback
  frame cost dropped 144 B/level in this slice.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
- [#485](https://github.com/Ambiguous-Interactive/NovaSharp/issues/485) tracks
  avoiding per-context global `Interlocked` identity allocation on non-direct
  callback contexts without losing retained-copy direct-invocation semantics.
