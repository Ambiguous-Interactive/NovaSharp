# Session 333 — host-entry call copies, result wrapping, and synchronous-entry cleanup

Advances the synchronous CLR-to-Lua re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) and the
Phase A5 host-entry/call-frame gates in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108), with
Unity-compatible dependency and stack constraints preserved. No Lua-visible
behavior, bytecode format, public facade API, or Unity payload dependency
changed.

## Backlog and CI review

- Open issues at start: 125 across cursor pages 50 + 50 + 25 + 0 (page 4
  returned zero, so pagination is exhausted). No open or draft pull requests.
  `main` CI at `f2e8fc42` was green for CSharpier, Benchmarks, Tests, and Pages;
  Instruction Count is schedule/manual-only and did not run for that push.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice continues the active
  Unity-style re-entry stack lane and the CLR-to-Lua host-entry path work in
  `#108`/`#445`.

## Change

- **Host entries accept immutable values by reference.** `Processor.CallCore`,
  `PushClrToScriptStackFrame`, and the fixed-arity `Processor.Call` overloads
  take `in LuaValue`; `Script.CallValuesValidated` two/three-argument overloads
  and `LuaEngine.Call`/`LuaFunction.Call` argument paths validate in place and
  pass `in` values instead of creating `ToDynValueAfterOwnerChecked` copies.
  `PushClrToScriptStackFrame` splits the host-function setup from the
  coroutine top-of-stack overload and inlines the shared
  `AttachClrToScriptStackFrame` helper with the same value-stack rollback on
  overflow.
- **Result wrapping avoids by-value copies.** `LuaValue.Wrap`,
  `LuaValue.WrapResult`, `LuaEngine.Wrap`/`WrapResult`, and the
  `GetOwnerScript` extension take `in LuaValue`; scalar results return without
  a scalarization copy, explicit `Void` returns map directly to `Nil`, and
  tuple results still scalarize and validate ownership.
- **Synchronous-entry release is centralized and cheaper.**
  `LeaveProcessor(bool leaveSynchronousEntry)` restores the thread-wide
  synchronous depth inside its existing finally block, removing the nested
  finally funclet from `CallCore` and `CallChunkCore`. Suspended/dead coroutine
  cleanup also runs from that shared leave path, preserving exception-safe
  cleanup without a nested try/finally in `ResumeCoroutineCore`.
- **Hot guard prologues are split or inlined.** The sandbox call-stack guard
  keeps its unrestricted fast check inline and moves limit handling to a
  non-inlined slow helper. `IsTailCallReturnSite` inlines with a single
  validated bounds check and `InstructionStore.GetExecutableUnchecked`
  replacing the duplicate range check.
- **Coverage.** Added the all-version fixture
  `CompilerDispatchFoldingTUnitTests/HostEntryAndResultWrappingMatchAcrossDispatchModes.lua`
  and C# test `HostEntryAndResultWrappingMatchAcrossDispatchModes` covering
  0–3 argument calls, tail calls, varargs, empty/multi-return rows, coroutine
  yield/resume values, `pcall` errors, direct facade `LuaFunction.Call` and
  `LuaEngine.Call` overloads, span calls, no-value/multi-return scalarization,
  `Void`-first tuple normalization, and failure wrapping across plain,
  sandbox-instrumented, and stepping-debugger dispatch modes.

## Rejected probes

- Replacing `FastStack.ClearDeadRange`'s `Array.Clear` with a short zero-store
  loop moved native work into the JIT and raised `OneResultCall` quiet
  instructions by +3.1% for a net ~3 instruction gain per call; rejected.
- Repacking `LuaValue`'s type and integer bit into one field made the 24-byte
  struct eligible for field-wise JIT copies, but masking `Type` in the dispatch
  loop raised `OneResultCall` quiet instructions by +2.4% overall; rejected.
- Storing the integer subtype as a singleton marker in `_object` reduced copy
  helper cost but added object checks in hot loops and raised `OneResultCall`
  by +3.2%; rejected.
- `Unsafe.AsRef` eliminated the one-argument `CallArguments1` copy (−7
  instructions per host call) but added a direct
  `System.Runtime.CompilerServices.Unsafe` runtime reference, failing
  `RuntimeDependencySurfaceTUnitTests`; rejected to keep the four-DLL Unity
  payload contract.

## Unity-style re-entry stack check

Same-host `scratch/StackProbe` with tiering and PGO disabled (the shared
synchronous-entry ceiling remains 32 with `MaxRequireDepth` 31; Unity
Mono/IL2CPP measurements remain blocked on `#294`):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 1,344 | 1,344 | 0 |
| `string.format('%s', self)` via `__tostring` | 1,456 | 1,440 | **−16 (−1.1%)** |
| `table.sort` comparator callback | 1,600 | 1,584 | **−16 (−1.0%)** |

The 1 MiB bounded-thread re-entry tests pass unchanged.

## Deterministic instruction counts

Saved-arm callgrind run (four baseline runs plus one candidate profile per
scenario; base `f2e8fc42`; report `artifacts/instruction-deltas-s333.md`,
equal output digests; work directory `/tmp/opencode/ic-333-final2`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 6,709,584 | 6,704,988 | −0.068% | −0.033% | +0.408% | 0.0000% | 0.0016% | 0.059% | equal | **PASS** |
| `OneResultCall` | 10,018,990 | 9,584,672 | **−4.335%** | −4.340% | −0.250% | 0.0000% | 0.0011% | 0.056% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 8,716,418 | 8,380,398 | **−3.855%** | −3.836% | +0.189% | 0.0000% | 0.0002% | 0.042% | equal | **IMPROVEMENT** |
| `TableGetSet` | 20,811,604 | 20,792,288 | −0.093% | −0.096% | −0.065% | 0.0000% | 0.0096% | 0.023% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh` — 16,394 passed, 0 failed, 0 skipped.
- Focused suites: `HostEntryAndResultWrappingMatchAcrossDispatchModes` (5),
  `CompilerDispatchFolding` (203), and
  `InterpreterReferencesOnlyTheSupportedRuntimeAssemblies` (1) — all passed.
- Full Lua fixture comparisons (2,638 fixtures per version):
  - Lua 5.1 — 1,161 match / 0 mismatch / 170 both-error; enforced ratchet
    passed.
  - Lua 5.2 — 960 / 0 / 131; enforced ratchet passed.
  - Lua 5.3 — 1,151 / 0 / 245; enforced ratchet passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,281 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; monitor mode passed.
  - Lua 5.5 — 1,335 / 0 / 267; enforced ratchet passed.
  - The new fixture matched reference Lua 5.1–5.5 directly.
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
