# Session 332 — plain-dispatch frame and return helpers

Advances the synchronous CLR-to-Lua re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) and the
Phase A5 hot call/return/yield frame work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108), including
Unity-compatible stack constraints in the same lane. No Lua-visible behavior,
bytecode format, public facade API, or Unity payload dependency changed.

## Backlog and CI review

- Open issues at start: 125 across cursor pages 50 + 50 + 25 + 0 (page 4
  returned zero, so pagination is exhausted). No open or draft pull requests.
  `main` CI at `b01381d9` was green for CSharpier, Benchmarks, Tests, and Pages.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice takes the next recorded
  `#445` item: reduce the shared `RunPlainDispatchLoop` dispatch frame.

## Change

- **Shared plain-dispatch frame shrinks by 160 B.** `RunPlainDispatchLoop`'s
  JIT frame falls from 408 to 248 bytes of stack allocation (456 → 296 B
  including pushed registers), and its prologue no longer zero-initializes
  LuaValue stack temporaries.
- **Yield and native-return paths leave the loop frame.** `HandleYieldFromPlainDispatch`
  and `PopPlainDispatchReturnValue` are non-inlined helpers, removing the
  popped/scalarized `LuaValue` temporaries from every recursive dispatch frame
  while preserving yield validation and deferred stack handling.
- **Void returns leave the hot value-return path.** `TryFastReturnVoid` owns the
  `NumVal == 0` return mechanics, keeping the common value return inline after a
  whole-method `TryFastReturn` outline measured a +1.43% `OneResultCall`
  instruction regression. `ReturnCallFrame`'s trim path moved to a non-inlined
  helper, and its retained-cache path reloads the cache fields after
  `CallStackItem.Reset` so the retained array and count are not spilled across
  the reset call.
- **Boolean conversions and block exits keep smaller shared frames.**
  `ExecuteToBool` and `ExecNot` are non-inlined helpers shared by the plain and
  instrumented loops, removing the `LuaValue.FromBoolean` temporaries from the
  dispatch frame. `ExecLeave` and `ExecExit` are explicitly non-inlined so their
  instruction-pointer and frame spills stay out of the hot loop.
- **Coverage.** Added the all-version fixture
  `CompilerDispatchFoldingTUnitTests/PlainDispatchFramePathsMatchAcrossDispatchModes.lua`
  and C# test `PlainDispatchFramePathsMatchAcrossDispatchModes`, covering
  built-in and metamethod-backed comparison `ToBool`, `not`, local/literal
  reads, void and value returns, block `Leave`/`Exit`, and coroutine
  yield/resume across plain, sandbox-instrumented, and stepping-debugger
  dispatch modes. The `__lt`/`__eq` metamethods return scalar and empty
  non-boolean results so `OpCode.ToBool` is dispatched in plain and
  instrumented modes as well as under the debugger.

## Rejected probes

- Outlining the whole `TryFastReturn` helper increased `OneResultCall` quiet
  instructions by +1.43% (+975k in the helper against −959k in the loop).
- Outlining `FastStack.CropAtCountKeepingTop` saved another 32 B of frame but
  raised `OneResultCall` quiet instructions by +0.75%.
- Adding a `FastStack.Push(in T)` overload or reference-push helper inflated
  the dispatch frame by 80–112 B through defensive/duplicate struct copies.
- Outlining `ExecBeginFnAndFusedArgs` saved only 16 B and raised `OneResultCall`
  quiet instructions by +0.85%.

## Unity-style re-entry stack check

Same-host `scratch/StackProbe` with tiering and PGO disabled (the shared
synchronous-entry ceiling remains 32 with `MaxRequireDepth` 31; Unity
Mono/IL2CPP measurements remain blocked on `#294`):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 1,504 | 1,344 | **−160 (−10.6%)** |
| `string.format('%s', self)` via `__tostring` | 1,616 | 1,456 | **−160 (−9.9%)** |
| `table.sort` comparator callback | 1,760 | 1,600 | **−160 (−9.1%)** |

The 1 MiB bounded-thread re-entry tests pass unchanged.

## Deterministic instruction counts

Saved-arm callgrind run (four baseline runs plus one candidate profile per
scenario; base `b01381d9`; report `artifacts/instruction-deltas-s332.md`,
equal output digests; work directory `/tmp/opencode/ic-332-final`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 6,743,159 | 6,709,676 | −0.497% | −0.493% | −0.670% | 0.0000% | 0.0038% | 0.051% | equal | **PASS** |
| `OneResultCall` | 10,053,284 | 10,020,722 | −0.324% | −0.283% | +0.155% | 0.0000% | 0.0200% | 0.029% | equal | **PASS** |
| `CoroutineResume` | 8,733,033 | 8,716,635 | −0.188% | −0.175% | −0.317% | 0.0000% | 0.0012% | 0.040% | equal | **PASS** |
| `TableGetSet` | 20,896,568 | 20,813,731 | −0.396% | −0.407% | −0.506% | 0.0000% | 0.0012% | 0.015% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed. The shared
`RunPlainDispatchLoop` body fell in every scenario (−35,626 in `ExecIncr`,
−159,828 in `OneResultCall`, −241,764 in `CoroutineResume`, and −93,226 in
`TableGetSet`); the new yield/return helpers absorb part of that reduction
while the prologue zero-init removal adds to the net win.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,389 passed, 0 failed, 0 skipped.
- Full Lua fixture comparisons (2,637 fixtures per version):
  - Lua 5.1 — 1,160 match / 0 mismatch / 170 both-error; enforced ratchet
    passed.
  - Lua 5.2 — 959 / 0 / 131; enforced ratchet passed.
  - Lua 5.3 — 1,150 / 0 / 245; enforced ratchet passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,280 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; ratchet passed (monitor mode for local reference drift).
  - Lua 5.5 — 1,334 / 0 / 267; enforced ratchet passed.
  - The new fixture matched reference Lua 5.1–5.5 directly and in the full
    comparisons.
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,079
  snippets, no generated manifest diff.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL runtime
  payload unchanged.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links,
  documentation/naming/spelling audits, fixture catalog, branding, namespace
  alignment, tooling consistency, PLAN hygiene, VM hot-path allocation lint,
  suppression/test lint, LLM skill index, and Liquid checks).

## Residual

- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445)
  remains open for Unity Mono/IL2CPP stack measurements blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) and any
  further synchronous re-entry reductions.
- [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) remains
  open for the remaining Phase A5 call-frame, script-construction, and
  coroutine lifecycle gates.
- [#483](https://github.com/Ambiguous-Interactive/NovaSharp/issues/483) still
  tracks the ref-based `FastStack` API parity under `USE_DYNAMIC_STACKS`.
