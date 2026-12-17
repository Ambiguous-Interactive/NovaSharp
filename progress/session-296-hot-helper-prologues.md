# Session 296 — hot helper prologues, call-path copies, and startup registration

Advances Phase A5 hot call/helper costs in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) and
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) with
deterministic callgrind evidence. No Lua-visible behavior, bytecode format,
public API, or Unity payload dependency changed.

## Backlog and CI review

- Open issues: 126 across three REST pages (50 + 50 + 26, so pagination is
  exhausted). No open pull requests or draft PRs at session start. `main` CI
  was green at `54163c78` (Tests, CSharpier, Benchmarks, Pages).
- Highest gameplay-impact open issues remain the host-process crashes and
  semantic divergences (recursive `__tostring` through `string.format`
  [#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393),
  non-callable `__tostring` escaping `pcall`
  [#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392),
  `__mode` weak tables [#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415),
  the CLI abort [#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374),
  `io.open` modes [#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362));
  this session took the active A5 performance lane named in `PLAN.md`.

## Investigation

The saved-arm callgrind profiles after session 295 showed these remaining
self-instruction costs:

- `Script::CallValues(LuaValue, LuaValue)` plus its static guard lambda and the
  generic `ExecuteWithCompatibilityGuard(TState, TResult)` state tuple dominated
  the host-call path (`OneResultCall`), with a large zeroed stack frame from the
  inlined state/`ClrCallArguments` temporaries.
- `Processor::Call` and `PushClrToScriptStackFrameCore` copied the ~200-byte
  `ClrCallArguments` struct twice per call, and `ResumeCoroutine` did the same
  for coroutine resumes.
- `ExecArgs` paid span validation and a generic copy loop even for the dominant
  zero-argument and one-scalar-argument cases.
- `ExecIndexBasic`/`ExecIndexSetBasic` and generic `ExecIndex` carried both
  literal/named and dynamic handlers plus slow-path state in one frame.
- Built-in module registration recomputed `NormalizeUppercaseRuns` through
  `ToUpperUnderscore` twice per name and built module method names twice
  (selection then descriptor construction), with a `HashSet`/closure per name.
- `Sub`, `Mul`, `Mod`, `Div`, `FloorDiv`, `Power`, negation, bitwise/shift/not,
  and equality kept coercion/metamethod slow paths inline in their hot methods.
- `ExecForLoop` cleared per-iteration loop scope slots with a bounds-checked
  loop body.

## Change

- `Script` call overloads inline the compatibility guard try/catch instead of
  passing a `(processor, function, args...)` tuple through a static lambda;
  exception decoration is unchanged.
- `Processor` and coroutine call paths pass `ClrCallArguments` by `in`, removing
  defensive struct copies; `ExecArgs` adds direct zero-argument and single-scalar
  binding paths (preserving tuple/void expansion and varargs slow paths).
- Index dispatch routes `IndexN` to `ExecIndexNamed` and `Index`/`IndexSet`
  literals to named helpers so the dynamic `ExecIndexBasic`/`ExecIndexSetBasic`
  paths keep small frames; both dispatch loops stay in sync.
- `ExecSub`/`Mul`/`Mod`/`Div`/`FloorDiv`/`Power`/`Neg`/bitwise/`Eq` move their
  coercion, metamethod, and error branches into non-inlined slow helpers with
  identical stack consumption. `ExecOrderingMetamethod` is non-inlined.
- `NormalizeUppercaseRuns` becomes a single-pass ASCII fast path with a
  stack/array buffer and exact Unicode fallback, removing the intermediate
  snake-case string and second builder. `GetModuleNameVariants` uses a small
  linear-deduped buffer instead of a `HashSet`/closure, and
  `SelectPreferredBuiltInModuleMethods` returns precomputed names so descriptor
  construction does not recompute them.
- `ExecForLoop` special-cases clearing one loop-scope slot. Two measured
  alternatives were rejected and reverted: extracting the float branch into a
  helper (`ExecForLoop` +261,760 instructions in `ExecIncr` and +146,176 in
  `TableGetSet`), and calling `Array.Clear` for scope clearing (saved 46,848 in
  `TableGetSet` but cost 65,472 in `ExecIncr`, net worse across the lane).
- `InstructionFieldUsage` now classifies `BitAnd`/`BitOr`/`BitXor`/`BitNot`/
  `ShiftLeft`/`ShiftRight`/`FloorDiv` as no-field instructions. Loading a chunk
  containing `//` while a debugger is attached threw
  `NotImplementedException` from `Instruction.ToString`; the new fixture exposed
  this pre-existing gap, now covered by a test that exercises every defined
  opcode.

## Coverage

- New five-version fixture
  `CompilerDispatchFoldingTUnitTests/ArithmeticAndIndexHelpersMatchAcrossDispatchModes.lua`
  and C# test of the same name run through the plain, sandbox-instrumented, and
  stepping-debugger loops. It covers arithmetic fast paths and metamethod/error
  slow paths, `__eq`/`__lt`/`__le`, literal/named/dynamic/non-string table
  indices and writes, per-iteration for-loop locals and closure captures,
  descending/float loops, and Lua 5.3+ floor-division/bitwise fast paths and
  metamethod fallbacks. Reference Lua 5.1/5.2 produce the common prefix and
  5.3-5.5 append the bitwise suffix, both asserted exactly.
- Added a data-driven `DescriptorHelpers` test for case/digit/separator/accented
  normalization edge cases, and `InstructionFieldUsage` coverage of every
  defined opcode.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, base `54163c78`; artifact
`artifacts/instruction-deltas-s296.md`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 10,206,943 | 9,752,785 | **−4.450%** | −4.421% | +0.043% | equal | **IMPROVEMENT** |
| `OneResultCall` | 16,325,406 | 14,514,947 | **−11.090%** | −10.917% | −0.250% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 15,044,641 | 13,905,938 | **−7.569%** | −7.345% | −0.956% | equal | **IMPROVEMENT** |
| `TableGetSet` | 31,062,052 | 29,569,895 | **−4.804%** | −4.801% | −0.901% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed with 0.0000% baseline spread
and at most 0.0012% leave-one-out null spread.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 17,382 passed, 0 failed, 0 skipped.
- Focused classes: `CompilerDispatchFolding` (60 passed),
  `InstructionFieldUsageExtensions` (19 passed), `DescriptorHelpers` (28
  passed), `ModuleRegister` (67 passed).
- Full Lua fixture comparison 5.1–5.5 after adding the comparable fixture: 5.1
  (1129 match / 236 both-error), 5.2 (926 / 178), 5.3 (1117 / 292), and 5.5
  (1297 / 314) match reference exactly with zero mismatches or ratchet changes.
  5.4 reproduces only the two known devcontainer reference artifacts
  (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
  and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,238
  snippets, 533 NovaSharp-only, 1,705 comparable (new fixture is hand-authored
  and standalone; corpus counts unchanged); `tools/test_lua_fixture_metadata.py`
  6/6 passed.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the unchanged 4-DLL runtime payload; no new dependency added.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- `git diff --check` — clean.

## Residual

- `#438` remaining scope: `ExecForLoop` whole-method prologue/float-path
  experiments regressed the deterministic gate and were reverted; flat-fetch
  caching and opcode-switch-table rearrangement remain follow-up candidates.
  `#434` post-execution flat capacity growth remains open.
- The `InstructionFieldUsage` fix only classifies the missing no-field opcodes;
  no debugger behavior changed beyond no longer throwing when loaded code uses
  bitwise or floor-division opcodes.
