# Session 310 — hot host-call, argument, table, and coroutine paths

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the remaining hot-helper work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438), while keeping
Unity's synchronous re-entry stack budget flat and preserving the 4-DLL UPM payload.
No Lua-visible behavior, bytecode format, public facade API, or Unity dependency
changed.

## Backlog and CI review

- Open issues at start: 124 across three cursor pages (50 + 50 + 24; the final page
  reported `hasNextPage: false`, matching `totalCount: 124`). No open or draft pull
  requests. `main` CI at `a36a65e0` was green for Tests, Benchmarks, CSharpier, and
  Pages.
- Highest gameplay-impact open issues remain the semantic divergences (#415 weak
  tables, #322 backward-goto close ordering, #365–#381 io/string edge cases) and
  the blocked Unity Mono/IL2CPP execution evidence in #294. This slice stays in the
  active A5 performance/architecture lane while keeping the Unity stack budget in
  view.

## Change

- **Host calls stop carrying cold CLR-call branches.** `Script.CallValues` 0–7
  argument overloads now hand non-Lua callables to non-inlined
  `CallNonLuaFunction` helpers instead of keeping `ClrFunction` dispatch,
  dynamic-context creation, and legacy callback paths inline. The Lua-function hot
  path keeps only ownership checks, the processor call, and compatibility-context
  error wrapping in its frame.
- **Root-scope close marker.** `BuildTimeScopeFrame` emits `-1` for `BeginFn`'s
  `NumVal2` when the root block declares no `<close>` variable, and `ExecBeginFn`
  returns before scanning symbols or touching close pools unless a reused frame
  still has close state. Nested `<close>` blocks and tail-call frame reuse keep
  their existing cleanup behavior.
- **Single-parameter argument binding stays small.** `ExecArgs` handles the common
  zero/one plain-parameter cases before entering a non-inlined `ExecArgsGeneral`
  binder for multi-argument, varargs, and trailing tuple/void expansion.
- **Coroutine completion and stack callback paths.** `YieldRequest.Load` keeps its
  contiguous span path in the small hot method and moves indexed/tuple fallback to
  `LoadFromIndexedArguments`. `CallbackFunction` gains `FastStack<LuaValue>` overloads
  that build a span-backed `CallbackArgumentsView` directly, and that span constructor
  initializes its storage without routing through the 7-argument fixed constructor.
  `ResumeCoroutine` moves result classification and the Lua 5.5 self-close handler to
  non-inlined helpers, shrinking its hot frame.
- **Table integer and stack fast paths.** `TableStorage` moves positive-integer hash
  fallbacks for get/set/update out of the inlined array fast paths. `Table.TrySetExistingIntegerValue`
  splits its cold ownership-check branch and inlines its no-ownership core into the
  VM's table-set handler. `FastStack.Push` uses one bounds check on its growth-free
  path, and small `RemoveLast` batches clear with a short zero-store loop instead of
  the `Array.Clear` helper; large batches still use `Array.Clear`.
- **Regression coverage.** Added the all-version fixture
  `CompilerDispatchFoldingTUnitTests/ArgumentsLoopsTablesAndYieldsMatchAcrossDispatchModes.lua`
  with a plain/instrumented/debugger test covering argument arities, trailing
  tuple/void calls, numeric for-loop scope clears, closures, array/sparse/hash
  integer table writes, and coroutine yields of zero through six values and
  expanded/discarded returns. Added the Lua 5.4/5.5 fixture
  `ProcessorStackOperationsTUnitTests/RootScopeCloseVariablesReleaseOnExit.lua`
  and test covering root, nested, and tail-called `<close>` scopes.

## Deterministic instruction counts

Saved-arm callgrind run (`python3 scripts/benchmarks/instruction-deltas.py --arms /tmp/opencode/ic-arms-s310 --work-dir /tmp/opencode/ic-profiles-s310-final4 --output /tmp/opencode/instruction-deltas-s310-final4.md --runs 4 --candidate-runs 1 --enforce`;
four baseline runs and one candidate run per scenario, identical output digests,
base `a36a65e0`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 8,268,780 | 8,183,968 | **−1.026%** | −1.054% | −0.002% | 0.0000% | 0.0000% | 0.060% | equal | **IMPROVEMENT** |
| `OneResultCall` | 13,347,182 | 12,808,449 | **−4.036%** | −3.963% | +0.285% | 0.0000% | 0.0016% | 0.043% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 12,647,244 | 12,190,280 | **−3.613%** | −3.507% | −0.344% | 0.0000% | 0.0009% | 0.039% | equal | **IMPROVEMENT** |
| `TableGetSet` | 25,826,278 | 25,665,309 | **−0.623%** | −0.617% | −0.102% | 0.0000% | 0.0181% | 0.021% | equal | **IMPROVEMENT** |

All four scenarios passed the quiet, total, native, and output-digest gates.
`CallValues(LuaValue, LuaValue)` dropped 176,128 instructions, `ExecBeginFn` dropped
225,344, and `ExecArgs` dropped 131,112 in `OneResultCall`. The coroutine callback
path dropped `CallbackArgumentsView` 594,065 and the old
`InvokeArgumentViewStack` 491,640, while `ResumeCoroutine` traded 327,759 into
`CompleteResume` and `YieldRequest.Load` moved its indexed fallback out of line.
`TableGetSet` traded `TrySetExistingIntegerValue`'s 1,523,712 self instructions into
`ExecIndexSetBasic` for a net reduction, and `RunPlainDispatchLoop` dropped across
ExecIncr/OneResultCall/TableGetSet.

## Unity re-entry stack check

Same-host `scratch/StackProbe` measurement with tiering and PGO disabled, baseline
`a36a65e0` (saved arm A) versus candidate (saved arm B), marking each synchronous
CLR-to-Lua re-entry level up to the existing 32-entry ceiling:

| Recursive path | Baseline B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 3,616 | 3,632 | +0.4% |
| `string.format('%s', self)` via `__tostring` | 3,888 | 3,648 | **−6.2%** |
| `table.sort` comparator callback | 5,408 | 5,424 | +0.3% |

The ceiling stays at 32 (`MaxRequireDepth = 31`) pending the blocked Unity
Mono/IL2CPP evidence in #294; the bounded 1 MiB stack tests remain green.

## Validation

- `dotnet build src/NovaSharp.sln -c Release -nologo` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,239 passed, 0 failed, 0 skipped.
- Focused suites: `ProcessorStackOperations` (28/28),
  `CompilerDispatchFolding` (90/90), `BuildTimeScopeFrame` (6/6),
  `CoroutineModule` (441/441), `CallbackFunction` (30/30),
  `CallbackArguments` (69/69), `TableStorage` (76/76), `TableLibrary` (23/23).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074 snippets
  (438 NovaSharp-only, 1,636 comparable); `python3 tools/test_lua_fixture_metadata.py`
  — 3 passed.
- Full Lua fixture comparison after adding the two fixtures (2,609 total):
  - Lua 5.1 — 1,137 match / 0 mismatch / 170 both-error; enforce passed.
  - Lua 5.2 — 936 match / 0 mismatch / 131 both-error; enforce passed.
  - Lua 5.3 — 1,127 match / 0 mismatch / 245 both-error; enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,257 match / 2 known devcontainer
    reference artifacts (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`)
    / 255 both-error; ratchet 0 new/changed.
  - Lua 5.5 — 1,310 match / 0 mismatch / 267 both-error; enforce passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  4-DLL runtime payload and Roslyn 4.3 `[LuaObject]` generator.
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- Independent adversarial review found no runtime correctness or semantic
  regressions; its test/robustness findings were addressed before commit:
  fixtures print their summaries for the reference-comparison harness, the
  Lua 5.4 fixture uses `5.4+`, targeted tests cover `BeginFn` `-1` cleanup and
  `ToFirstBlock` marking, `FastStack` validation order and null-input errors,
  zero-symbol `ExecArgs` range validation is preserved, and the
  `ToFirstBlock` `-1` sentinel is documented.
- Post-work reflection recorded the verified out-of-line slow-helper frame
  inflation lesson in `.llm/skills/aggressive-inlining/references/REFERENCE.md`
  (the `PushSlow(LuaValue)` experiment grew dispatch frames by 80 bytes and
  re-entry stack by 128 B/level until the growth branch stayed inline).
- CodeRabbit found that the new zero-parameter `ExecArgs` range check used
  `numargs > 0` and therefore skipped validation for negative malformed counts;
  fixed to `numargs != 0` and added a direct `ExecArgsRejectsNegativeArgumentCountForZeroParameters`
  regression test.

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for comparison/bitwise slow-path tuning, `ExecForLoop`/`InternalExecCall`
  frame probes, and the flat-fetch/opcode-switch probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP stack measurements; the x86-64 string-format re-entry
  path improved 6.2%, while gsub/sort stack cost stayed within 0.4%.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
- [#475](https://github.com/Ambiguous-Interactive/NovaSharp/issues/475) tracks
  randomized string-hash collision modes occasionally tripping the
  instruction-count total-spread gate during baseline sampling; the first
  CoroutineResume run was `NOISY` from a 0.846% baseline spread, and a rerun of
  the same saved arms passed with 0.025% excluded noise.
