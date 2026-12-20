# Session 304 — reference-backed hot arithmetic stack fast paths

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the residual arithmetic work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) with
deterministic instruction-count reductions. No Lua-visible behavior, bytecode
format, public facade API, or Unity payload dependency changed.

## Backlog and CI review

- Open issues: 124 across two cursor pages (100 + 24; pagination exhausted by
  explicit page requests). No open or draft pull requests.
- `main` CI was green at `1419d6bf` (48 checks: all completed checks success or
  skipped, including the 15 cross-platform Lua comparisons and Pages deploy).
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#461` `package.preload` searchers, `#371` Lua 5.5 length,
  `#322` backward-goto close ordering, `#457`/`#456` file I/O) and the Unity
  Mono/IL2CPP execution evidence in `#294`. They stay queued behind the active
  A5 performance lane in `PLAN.md`.

## Change

- **Arithmetic fast paths use stack references.** `ExecAdd`, `ExecSub`,
  `ExecMul`, `ExecMod`, `ExecDiv`, `ExecFloorDiv`, `ExecPower`, and `ExecNeg`
  now read and replace the operand slots through `FastStack<T>.PeekReference`
  instead of copying `LuaValue` structs through `Pop`/`Peek`/`ReplaceTop`/`Push`.
  Integer fast paths keep the existing wrapping and version-profile semantics,
  while modulo and floor-division by zero still consume both operands before
  throwing.
- **Slow paths are split out of hot frames.** Number-only and coercion/metamethod
  fallbacks live in `NoInlining` `Exec*NumberSlow` helpers, keeping the integer
  dispatch frame small. Shared `LuaIntegerHelper.ModuloByZero` and
  `FloorDivideByZero` factories keep the error text in one place.
- **Compatibility profile is cached on `ScriptOptions`.** The internal
  `IsFloatOnlyArithmetic` flag updates whenever `CompatibilityVersion` changes,
  so arithmetic hot paths avoid resolving and projecting the version on every
  operation while still honoring runtime option changes.
- Rejected experiments measured with the saved-arm callgrind harness:
  - Caching the flat instruction array/count in `RunPlainDispatchLoop` regressed
    all four scenarios (`ExecIncr` +4.13%, `OneResultCall` +1.85%,
    `CoroutineResume` +1.26%, `TableGetSet` +4.12%) because the extra live
    locals spilled and duplicated bounds checks. Rejected.
  - Replacing the instruction-store array index with `Unsafe.Add` over an
    `AsSpan()` reference did not remove the bounds-check work (JIT emitted the
    span length load and sign extension) and was neutral. Rejected.
  - Replacing `ExecForLoop`'s three `PeekReference` calls with a top-span
    accessor regressed `ExecForLoop` by 48,960 instructions. Rejected.
- Added the five-version fixture
  `ArithmeticStackShapesMatchAcrossDispatchModes.lua` and its C# test running
  plain, sandbox-instrumented, and stepping-debugger dispatch loops; added a
  `ScriptOptions` test that switches compatibility version after compilation
  and verifies arithmetic result subtype changes. Corpus extraction remains
  2,065 snippets with curated metadata preserved.

## Deterministic instruction counts

Saved-arm callgrind run
(`python3 scripts/benchmarks/instruction-deltas.py --arms artifacts/instruction-count/arms --output artifacts/instruction-deltas-s304.md --enforce`;
four baseline runs and one candidate run per scenario, identical output
digests, base `1419d6bf`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 9,226,605 | 8,653,198 | **−6.215%** | −6.200% | −0.027% | equal | **IMPROVEMENT** |
| `OneResultCall` | 13,935,805 | 13,792,478 | **−1.028%** | −1.008% | −0.275% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 14,042,824 | 14,042,857 | +0.000% | −0.012% | −0.183% | equal | **PASS** |
| `TableGetSet` | 27,842,855 | 26,696,008 | **−4.119%** | −4.106% | +0.044% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed. `ExecAdd` fell by 573,440
instructions in `ExecIncr`, 143,360 in `OneResultCall`, and 1,146,880 in
`TableGetSet`.

## Validation

- `dotnet build src/NovaSharp.sln -c Release -nologo` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,136 passed, 0 failed, 0 skipped.
- Focused tests:
  - `./scripts/test/quick.sh ArithmeticStackShapes` — 5 passed (Lua 5.1–5.5).
  - `./scripts/test/quick.sh ChangingCompatibilityVersionUpdatesArithmeticProfile`
    — 1 passed.
- Reference `lua5.1`–`lua5.5` all produce the fixture's expected output
  `3|-3|42|true|1|true|-5|7|-2.5|true|true|true|true|true|true|true|true|true|true|true|false|30|10|8|3|true|1|3:12|add|sub|mul|div|mod|pow|unm|add,sub,mul,div,mod,pow,unm|false|2|100|15`.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,065
  snippets; `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` and
  `python3 scripts/lint/check-plan-hygiene.py` — clean.
- Full Lua fixture comparison after adding the fixture:
  - Lua 5.1 — 1,127 match / 0 mismatch / 168 both-error, enforce passed.
  - Lua 5.2 — 926 match / 0 mismatch / 130 both-error, enforce passed.
  - Lua 5.3 — 1,117 match / 0 mismatch / 244 both-error, enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,246 match / 254 both-error,
    reproducing only the two known devcontainer reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
  - Lua 5.5 — 1,299 match / 0 mismatch / 266 both-error, enforce passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the same
  runtime payload dependencies and generated interop.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown, naming,
  spelling, fixture catalog, plan hygiene, suppressions, test lint, skill index,
  Liquid).

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for comparison/bitwise slow-path tuning, `ExecForLoop`/`ExecArgs`/
  `InternalExecCall` frame probes, and the recorded flat-fetch/opcode-switch
  rejections.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP re-entry stack measurements.
