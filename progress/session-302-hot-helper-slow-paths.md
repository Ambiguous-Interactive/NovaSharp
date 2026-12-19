# Session 302 — hot arithmetic, numeric-for, and table-index helper slow paths

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the remaining hot-helper work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) with
deterministic instruction-count reductions. No Lua-visible behavior, bytecode
format, public facade API, or Unity payload dependency changed.

## Backlog and CI review

- Open issues: 127 across two cursor pages (100 + 27; pagination exhausted by
  `gh api --paginate`). No open or draft pull requests. `main` CI was green at
  `817a986c` (all completed check runs success or skipped, including all 15
  cross-platform Lua comparisons).
- The active performance queue in `PLAN.md` names the remaining `#438`
  flat-fetch/opcode-switch probes and Unity Mono/IL2CPP re-entry stack
  measurements in `#445`. This slice completes the arithmetic, numeric-for, and
  table-index hot-helper slow-path work in `#438`; those two follow-ups remain
  open.

## Change

- **Arithmetic hot paths avoid scalar copies and large slow-path frames.**
  `ExecAdd`, `ExecSub`, `ExecMul`, `ExecMod`, `ExecDiv`, `ExecFloorDiv`,
  `ExecPower`, and `ExecNeg` read raw stack operands on their integer and number
  fast paths instead of materializing `ToScalar()` copies. Their `NoInlining`
  slow paths now take only `instructionPtr` and reload operands from the value
  stack, so the metamethod/coercion argument block and stack frame no longer
  inflate the hot method prologue. The float number path stays inline and the
  integer fast path keeps its profile-aware wrapping and version behavior.
- **Numeric-for back edges use direct stack slot references.** `ExecForLoop`
  reads and updates the `[limit, step, index]` triple through a new
  `FastStack<T>.PeekReference`, replacing repeated `Peek`/`Set` index arithmetic
  and bounds checks with one check per slot.
- **Table index fast paths split fallback work.** `ExecIndexBasic` and
  `ExecIndexSetBasic` check a raw table base with a positive in-range integer
  key before delegating non-integer keys, out-of-range keys, non-table bases,
  and scalar adjustment to a `NoInlining` fallback. Misses still route through
  the existing slow path with `skipTableLookup: true`, preserving metamethod
  and `__newindex` behavior.
- Added the five-version fixture
  `HotPathSlowPathsMatchAcrossDispatchModes.lua` and C# test running it through
  the plain, sandbox-instrumented, and stepping-debugger loops, covering
  integer/float/string arithmetic, metamethod fallbacks, numeric-for scope
  clearing and captures, and table integer/non-integer/out-of-range index paths.
  Added a `FastStack` test for `PeekReference` read/write behavior. Corpus
  extraction remains 2,065 snippets and fixture metadata validation passed.

## Deterministic instruction counts

Saved-arm callgrind run
(`python3 scripts/benchmarks/instruction-deltas.py --arms artifacts/instruction-count/arms --output artifacts/instruction-deltas-s302.md --enforce`;
four baseline runs and one candidate run per scenario, identical output
digests, base `817a986c`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 9,749,716 | 9,226,388 | −5.368% | −5.355% | −0.077% | equal | **IMPROVEMENT** |
| `OneResultCall` | 14,030,450 | 13,936,242 | −0.671% | −0.636% | −0.002% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 13,616,498 | 13,616,606 | +0.001% | −0.179% | +0.262% | equal | **PASS** |
| `TableGetSet` | 29,559,853 | 27,843,373 | −5.807% | −5.798% | −0.363% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed.

## Float-path check

A temporary Lua 5.4 float-loop probe compared the same saved baseline and
candidate binaries under callgrind: `ExecAdd` 2,342,912 -> 1,966,080 self
instructions, `ExecMul` 2,490,368 -> 2,129,920, and total self instructions
1,401,772,565 -> 1,399,041,440, confirming the inline number fast path avoids
any float-arithmetic regression.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,105 passed, 0 failed, 0 skipped.
- Full Lua fixture comparison after adding the fixture:
  - Lua 5.1 — 1,126 match / 0 mismatch / 168 both-error, enforce passed.
  - Lua 5.2 — 925 match / 0 mismatch / 130 both-error, enforce passed.
  - Lua 5.3 — 1,116 match / 0 mismatch / 244 both-error, enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,245 match / 254 both-error,
    reproducing only the two known devcontainer reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
  - Lua 5.5 — 1,298 match / 0 mismatch / 266 both-error, enforce passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,065
  snippets; `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the same
  runtime payload references and generated interop.
- VM hot-path allocation lint, plan hygiene, LLM skill index, Liquid, and
  Markdown link checks passed.
- `bash ./scripts/dev/pre-commit.sh` — passed.

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for the flat-fetch/opcode-switch probes and remaining comparison/bitwise
  slow-path tuning.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP stack measurements.
