# Session 340 — math/interop fast paths and reliable benchmark ratchet

Advances the Phase A5/A4.5 math, table, and host-boundary work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108), refreshes
the hosted Phase A0 allocation baseline for
[#92](https://github.com/Ambiguous-Interactive/NovaSharp/issues/92), and makes
the deterministic instruction-count ratchet cover the comparison suite's math
workloads and the CLR interop boundary while preserving exact Lua 5.1–5.5
behavior and the netstandard2.1/Unity constraints.

## Backlog and CI review

- Open issues: 125 across two MCP pages (100 + 25, final page `hasNextPage=false`;
  `totalCount=125`). No open or draft pull requests. Main CI at `b214399b`
  (session 339 merged as #513) was green for Tests, Benchmarks, CSharpier,
  Instruction Count, and Pages.
- The hosted Phase A0 baseline was still the 2026-09-18 capture. Refreshing it
  from the 2026-12-28 main `benchmark-results` artifact (run `52408957844`)
  lowers the protected allocation floor across compile and execute rows while
  leaving all 50 rows and zero phase-gate failures.

## Change

- **In-place numeric payload rewrites.** `LuaValue` gained checked-slot
  `OverwriteInteger`/`OverwriteFloat`/`OverwriteNumber` helpers; the VM
  arithmetic, literal-operator, unary-negation, and numeric-for back-edge paths
  rewrite the existing number slot instead of constructing a temporary
  `LuaValue` and re-clearing its unchanged type/reference fields.
- **Fewer calls on arithmetic and loop hot paths.** `ExecSub`, `ExecMul`,
  `ExecDiv`, and numeric literal `+`/`-`/`*`/`/` fast paths inline their number
  handling while keeping slow coercion/metamethod paths out of line.
  `ExecLoadUpvalue` writes directly through an alias instead of a no-inline
  call, numeric `ForLoop` updates controls in place, and `CallStackItem.Reset`
  unrolls the common 1–4 local scope clears.
- **Named-field cache and table-write fast path.** `NamedIndexCache` is now
  two-way set associative over the same 512-entry footprint so an instruction
  site serving several tables keeps both hot entries, and cached reads/writes
  use direct slot copies. `Table` writes to existing numeric/string/boolean
  nodes skip the cached node lookup duplication and tracking work that is a
  no-op for value-only updates; ownership checks, structural versions, and slow
  bookkeeping paths remain intact.
- **CLR boundary conversion improvements.** `LuaNumber.TryConvertToInteger`
  uses one guarded cast/compare range check preserving negative-zero, NaN,
  infinity, fractional, and 64-bit boundary semantics; `LuaValue.AsNumber` and
  `FromNumber` inline at hot facade boundaries, and LuaCallback returns such as
  the interop benchmark avoid extra call frames.
- **Deterministic benchmark ratchet coverage.** `WallstopStudios.NovaSharp.PerfScenarios`
  now includes `NBody` (100-step five-body simulation with named fields and
  `math.sqrt`), `SpectralNorm` (n=30 ten-pass multiplier), and `ClrInterop`
  (CLR-to-Lua calls plus Lua-to-CLR callbacks through the public facade).
  `instruction-deltas.py`, the instruction-count workflow, README, and
  noise-floor documentation include the expanded scenario set. When the
  accepted baseline predates newly added scenarios, the workflow keeps shared
  scenarios regression-gated, runs new scenarios through a marked null-arm
  stability check, and advances the accepted baseline only after the passing
  run; later runs gate the full set. A candidate that drops an accepted baseline
  scenario fails before reporting, and partial/completed reports are written
  and uploaded even when a gate fails. Hosted Phase A0 timing remains
  tolerance-gated because runner VMs vary, while the injected table-allocation
  baseline is refreshed from passing main-branch artifacts.
- **Tests and fixture.** Added a boundary matrix for
  `LuaNumber.TryConvertToInteger`, a two-way same-set cache coexistence test,
  and `NumericForAndNamedFieldWrites.lua` exercising numeric for loops, named
  field updates, and arithmetic folding across plain, sandboxed, and debugger
  dispatch modes.

## Measurements

Deterministic saved-arm callgrind gate (baseline `/tmp/opencode/s340-main` at
`b214399b` with the shared scenario runner, candidate after this change, four
baseline runs plus one candidate profile per scenario, equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Gate |
| --- | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,476,923 | 6,296,636 | -2.784% | -2.810% | **IMPROVEMENT** |
| `OneResultCall` | 9,185,424 | 9,042,058 | -1.561% | -1.586% | **IMPROVEMENT** |
| `CoroutineResume` | 8,051,172 | 7,985,652 | -0.814% | -0.821% | **IMPROVEMENT** |
| `TableGetSet` | 19,719,113 | 19,090,314 | -3.189% | -3.185% | **IMPROVEMENT** |
| `NBody` | 15,323,914 | 13,514,909 | -11.805% | -11.792% | **IMPROVEMENT** |
| `SpectralNorm` | 108,154,945 | 99,103,304 | -8.369% | -8.367% | **IMPROVEMENT** |
| `ClrInterop` | 13,828,619 | 13,274,457 | -4.007% | -4.019% | **IMPROVEMENT** |

The Phase A0 baseline refresh was regenerated with
`render-benchmark-deltas.py --write-phase-baseline` from the downloaded main
artifact; the same data passes `--enforce-phase-gates` with 50 baseline rows and
0 failures. Representative allocation drops include `new Script`-prepared bytecode
chunks (`NBody Compile` 475,676 → 184,746 B/op, `SpectralNorm Execute`
7,864 → 6,408 B/op, `StringFormat Execute` 3,081,976 → 30,376 B/op).

## Validation

- `bash ./scripts/build/quick.sh` and
  `dotnet build src/NovaSharp.sln -c Release -nologo` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full -c NamedIndexCache` then
  `./scripts/test/quick.sh -n` — 16,501 passed, 0 failed, 0 skipped.
- Focused: `LuaNumberTUnitTests` (90), `CompilerDispatchFoldingTUnitTests` (253),
  `LuaValueTUnitTests` (25), `TableTUnitTests` (661),
  `TableStorageTUnitTests` (86), `ValueSlotSemanticsTUnitTests` (59) — passed.
- New/extended fixture `NumericForAndNamedFieldWrites.lua` verified under
  reference `lua5.1`–`lua5.5`; corpus extractor regenerated (2,079 snippets,
  manifest unchanged), fixture metadata tests 3 passed.
- Lua comparison corpus: 5.1 (1,171 match / 0 mismatch / 170 both-error),
  5.2 (970 / 0 / 131), 5.3 (1,161 / 0 / 245), and 5.5 (1,345 / 0 / 267)
  enforced clean; 5.4 matched 1,291 with only the two pre-existing devcontainer
  reference artifacts (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`
  and
  `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`).
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean (9 allowlisted
  allocations); `python3 scripts/lint/check-suppressions.py` — clean (199
  suppressions); `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed;
  `python3 tools/test_render_benchmark_deltas.py` — 18 passed;
  `bash scripts/packaging/build-unity-package.sh` — passed with the four-DLL
  Unity runtime payload unchanged.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, mdformat and link
  check, documentation/naming/spelling audit refreshes, fixture catalog,
  branding, namespace alignment, tooling consistency, PLAN hygiene, VM
  hot-path allocation and suppression checks, yamllint, actionlint, skill
  metadata, Liquid syntax). Review follow-up edits to the workflow and README
  were revalidated with `bash ./scripts/dev/pre-commit.sh --lint-yaml-actions`
  and Markdown format/link checks.
- `not run`: Unity Mono/IL2CPP player measurements remain blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).

## Residual

- Unity Mono/IL2CPP execution-stack measurements and remaining call-frame,
  script-construction, coroutine-lifecycle, and global-import gates remain in
  [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) and
  [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445).
- Phase A0 baseline refresh remains a reviewed step from a passing hosted
  artifact rather than an automatic write-back to `main`; the deterministic
  instruction-count lane is the durable self-ratchet for hot-path instructions.
- The Phase A0 refresh covers the 50 comparison compile/cached-compile/execute
  and interop rows. The three Session 171 table-construction/fill chunk rows
  (table constructor, 32-entry int fill, and 3-field table chunks) are not
  Phase A0 scoreboard scenarios and remain unguarded in CI; deterministic
  allocation budgets for them are tracked in
  [#515](https://github.com/Ambiguous-Interactive/NovaSharp/issues/515).
  `new Script()` is guarded by
  `AllocationBaselineTUnitTests.ScriptConstructionRetainsLessThanTheA5Budget`.

## Post-merge native-gate follow-up

The first bootstrap instruction-count dispatch on merged `main` (run
`52439380242`) passed the new-scenario null-arm checks for `NBody`,
`SpectralNorm`, and `ClrInterop`, but failed the shared-scenario native gate:
native deltas were +1.28% to +1.77% against the 1.00% limit. `AggressiveInlining`
on the literal and regular arithmetic handlers expanded `RunPlainDispatchLoop`
by 2,304 machine-code bytes (+0.58% total JIT code), raising `libclrjit`
compilation instructions by 16–22M per process on the hosted .NET 10 runtime.

The follow-up restores `NoInlining` on `ExecBinaryLiteralAdd/Sub/Mul/Div`,
removes the forced inlining on `ExecSub/ExecMul/ExecDiv`, and keeps
`ExecLoadUpvalue` inline plus all in-place numeric, table-cache, and CLR
fast paths. Total JIT code size becomes 0.57% smaller than the pre-change
baseline. Local single-run callgrind checks against `b214399b` remain
improvements: `ExecIncr` −1.65%, `OneResultCall` −0.63%,
`CoroutineResume` −0.77%, `TableGetSet` −1.47%, `NBody` −8.76%,
`SpectralNorm` −3.53%, `ClrInterop` −3.61%.
