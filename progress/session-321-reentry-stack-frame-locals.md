# Session 321 — plain-dispatch frame locals and call-target peeks

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the Unity re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 126 across cursor pages 50 + 50 + 26 + 0, so pagination
  is exhausted. No open or draft pull requests. `main` CI at `c4b74654` was green
  for CSharpier, Benchmarks, Tests, and Pages; Instruction Count is
  schedule/manual-only and did not run for that push.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#322` backward-`goto` close ordering, `#365`–`#381` io/string
  edge cases) and the blocked Unity Mono/IL2CPP execution evidence in `#294`.
  This slice takes the active Unity re-entry stack lane in `#445` and the
  remaining hot-helper frame work in `#438`.

## Change

- **Rare tuple/void local and upvalue stores leave the plain dispatch frame.**
  `ExecStoreLcl` and `ExecStoreUpv` keep their scalar fast paths inline and move
  the `NumVal2 != 0` / tuple / void fallback into non-inlined
  `ExecStoreLclSlow` and `ExecStoreUpvSlow` helpers. This removes the fallback
  `LuaValue` locals from `RunPlainDispatchLoop`'s frame while preserving
  assignment order, to-be-closed handling, and upvalue slot semantics.
- **Swap exchanges stack slots by reference.** `ExecSwap` now takes two
  `FastStack<LuaValue>.PeekReference` views and uses one temporary instead of
  copying both `LuaValue` slots through local values, preserving aliased-slot
  and same-slot behavior while shortening the frame prologue.
- **Call targets are peeked by reference.** `InternalExecCallLuaNoTail` and
  `InternalExecTailCall` read the callable slot through
  `PeekReference(argsCount)` instead of copying a 24-byte `LuaValue` local.
  Frame setup consumes the slot before any value-stack mutation.
- Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/StoreTupleSwapAndCallTargetMatchAcrossDispatchModes.lua`
  and C# test `StoreTupleSwapAndCallTargetMatchAcrossDispatchModes`, covering
  tuple/void local and upvalue stores, colon-call `Swap`, side-effecting right
  comparison `Swap`, ordinary Lua calls, `pcall`, and `__call` targets across
  plain, sandbox-instrumented, and stepping-debugger dispatch modes. Reference
  Lua 5.1–5.5 all print and return
  `10|20|30|nil|nil|nil|10|20|30|nil|10|true|2|7|true|12`.

## Unity-style re-entry stack check

Same-host `scratch/StackProbe` with tiering and PGO disabled (1 MiB thread
ceiling and Unity Mono/IL2CPP measurements remain tracked by `#294`/`#445`):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 2,784 | 2,720 | **−64 (−2.3%)** |
| `string.format('%s', self)` via `__tostring` | 3,024 | 2,960 | **−64 (−2.1%)** |
| `table.sort` comparator callback | 4,752 | 4,688 | **−64 (−1.3%)** |

`RunPlainDispatchLoop`'s frame prologue also stops zeroing the removed
`LuaValue` stack temporaries, reducing per-entry dispatch overhead.

## Rejected probes

- Keeping the plain loop's cached `currentFrame` non-null across the whole loop
  regressed `CoroutineResume` quiet instructions by +0.907% (the cached frame
  became loop-carried in a register and needed reloads/prologue work); reverted.
- Changing `FindStringHashed` to direct ordinal string equality variants either
  tripped analyzers, increased quiet self instructions, or regressed the quiet
  gate; reverted.
- Force-inlining `ExecIndexBasic`/`ExecIndexSetBasic` into the plain loop saved
  1.85% quiet on `TableGetSet` but inflated JIT compilation enough to fail the
  native gate on `ExecIncr`/`CoroutineResume`; reverted.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --arms
/tmp/opencode/arms-321 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-321-final2 --output artifacts/instruction-deltas-s321.md
--enforce`; base `c4b74654`, equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 6,877,794 | 6,844,421 | −0.485% | −0.544% | −0.825% | 0.0000% | 0.0002% | 0.067% | equal | **PASS** |
| `OneResultCall` | 10,282,931 | 10,196,902 | −0.837% | −0.870% | −0.375% | 0.0000% | 0.0000% | 0.055% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 9,029,602 | 8,988,624 | −0.454% | −0.449% | −0.104% | 0.0000% | 0.0000% | 0.060% | equal | **PASS** |
| `TableGetSet` | 21,051,986 | 20,951,371 | −0.478% | −0.486% | +0.112% | 0.0000% | 0.0000% | 0.024% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed. Every scenario's
entire quiet delta is `RunPlainDispatchLoop` (−33,352 in `ExecIncr`,
−86,029 in `OneResultCall`, −40,978 in `CoroutineResume`, and −100,615 in
`TableGetSet`) from removing the stack temporaries and their prologue zeroing.

## Lua fixture comparisons

- Full Lua fixture comparisons after adding the fixture:
  - Lua 5.1 — 1,150 match / 0 mismatch / 170 both-error.
  - Lua 5.2 — 949 match / 0 mismatch / 131 both-error.
  - Lua 5.3 — 1,140 match / 0 mismatch / 245 both-error.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,270 match / 2 known
    devcontainer reference artifacts / 255 both-error
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`).
  - Lua 5.5 — 1,323 match / 0 mismatch / 267 both-error.
- All five reports show no both-error ratchet changes (0 new, 0 changed, 0
  missing; 2 stale baseline removals).

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,340 passed, 0 failed, 0 skipped.
- Focused suite: `CompilerDispatchFolding` — 160 passed.
- New fixture executed directly with reference `lua5.1`–`lua5.5` — all printed
  and returned `10|20|30|nil|nil|nil|10|20|30|nil|10|true|2|7|true|12`.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,075
  snippets (438 NovaSharp-only, 1,637 comparable); `python3
  tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL runtime
  payload unchanged (Unsafe, Infrastructure, Interpreter, ZString), with the
  debugger assemblies in their existing folder.
- `dotnet tool run csharpier check .` — 752 files checked, clean.
- Lint: `check-vm-hotpath-allocations.py`, `check-suppressions.py`,
  `check-plan-hygiene.py`, `check-platform-testhooks.py`, `check-test-finally.py`,
  `check-temp-path-usage.py`, and `git diff --check` — clean.
- `python3 scripts/benchmarks/count-instructions.py --self-test`,
  `ab-arms.py --self-test`, and `instruction-deltas.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed (formatting, Markdown links,
  documentation/naming/spelling audits, branding, namespace alignment, PLAN
  hygiene, VM hot-path allocation lint, suppressions, test lint, skill index,
  and Liquid checks).
- Full Lua fixture rows above add one matching fixture to every version relative
  to `c4b74654` (5.1 1,149→1,150; 5.2 948→949; 5.3 1,139→1,140; 5.4
  1,269→1,270; 5.5 1,322→1,323).

## Residual

- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP re-entry stack measurements and further frame
  reductions.
- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for the opcode-switch probe and remaining generic `InternalExecCall`
  frame probes.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
