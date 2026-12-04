# Session 255 — Compiled string-key hashes and single-lookup table writes

Issue: [#302](https://github.com/Ambiguous-Interactive/NovaSharp/issues/302).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 70 non-PR issues and
page 2 returned `0`, so pagination is exhausted. `gh pr list --state open`
returned no pull requests. The latest `main` commit `b166fb3f` was green for
Tests, Benchmarks, CSharpier, and Pages.

Gameplay-impact ranking keeps Lua-visible semantics first, then host API shape,
Unity compatibility, and throughput. This session takes the measured table-field
gap from the current comparison scoreboard: `NBody` executes at roughly 6x NLua
and field-heavy Lua programs are similarly dominated by string-keyed table
reads and writes.

## Slice

- `Instruction` now caches the table hash for a literal string index when the
  opcode is `Index`/`IndexN`/`IndexL`/`IndexSet`/`IndexSetN`/`IndexSetL`. The
  hash is recomputed on binary load and never serialized, so the chunk format
  is unchanged.
- `TableStorage` exposes hashed string probes and existing-only updates. The
  compiled hash is reused on every field read and existing-entry write, so the
  per-access string hash disappears from the hot path.
- `Table.TrySetExistingValue` updates a present non-nil entry without a second
  lookup. The VM calls it before `__newindex` resolution; absent and nil-valued
  keys still take the old path, and script-ownership checks remain.
- No public API changed. The fast path is internal and only used by the VM.

## Measurements

Same-host probes, Release build, separate baseline and patched worktrees, three
alternating rounds, CPU time (`TotalProcessorTime`) rather than wall time to
avoid scheduler noise. Each value is 300 executions of the unmodified comparison
`NBody` scenario or a field read/write loop with six fields per iteration.

| Scenario | Baseline CPU ms | Patched CPU ms | Change |
| --- | ---: | ---: | ---: |
| `NBody` (100 steps, 5 runs) | 738.3–906.9 | 591.0–636.2 | **20.0% faster** (best-of) |
| Field read/write loop (3 runs) | 20,515.9–21,103.6 | 13,689.0–14,213.5 | **33.3% faster** (best-of) |

Every patched round beat its paired baseline round. Allocated bytes per run were
identical before and after (`7,113.9 B` for `NBody`, `1,121.9 B` for the field
loop). A shorter 100-execution run also showed `TableIntFillIter` and
`TableMutation` within noise, so the change removes string hashing and the
duplicate existing-key lookup without moving integer-key table work.

Reference-valued writes still probe before validation, so a missing key reaches
`__newindex` without a new ownership error and an existing key is validated
before mutation. The one-lookup path applies to scalar values, which are the
hot field-write case.

## Verification

- `./scripts/test/quick.sh --full` — 16,838 passed, 0 failed (rerun after the
  ownership-ordering review fix; the final count is reported below).
- Focused TUnit: `TableStorageTUnitTests` 76/76, `MetatableTUnitTests` 96/96,
  `ProcessorBinaryDumpTUnitTests` 56/56, `TableTUnitTests` 646/646.
- Lua corpus with `--enforce` after the final fixture updates:
  - 5.1: 1,074 match / 237 both-error / 0 mismatch
  - 5.2: 864 / 179 / 0
  - 5.3: 1,050 / 293 / 0
  - 5.4: 1,172 / 304 / 2 (the two pre-existing local-reference cases)
  - 5.5: 1,225 / 314 / 0
  Every profile reports zero new/changed both-error entries. The new
  metamethod fixture prints `nil|missing=3,existing=4` under reference Lua
  5.1-5.5 and NovaSharp 5.1-5.5.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
- `dotnet tool run csharpier check .` — 867 files clean.
- `bash ./scripts/dev/pre-commit.sh` — runs before commit.

## Remaining

The A5 2–3x NLua exit gate remains open. Call dispatch and object indirection
still dominate `fib`/Hanoi; the next measured step remains the compact hot/cold
frame split or packed instruction storage.

The review also confirmed a pre-existing Lua 5.1 divergence that this slice
intentionally does not change: nil/NaN table indices reach `__newindex` instead
of erroring. It is tracked in
[#303](https://github.com/Ambiguous-Interactive/NovaSharp/issues/303) for a
version-gated Lua-parity slice.
