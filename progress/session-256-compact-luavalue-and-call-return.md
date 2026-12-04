# Session 256 — Compact LuaValue and return-path clearing

Issues: [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108),
[#95](https://github.com/Ambiguous-Interactive/NovaSharp/issues/95).

## Inventory and baseline

`gh api 'repos/Ambiguous-Interactive/NovaSharp/issues?state=open&per_page=100&page=1'`
returned 71 non-PR issues and no `Link` header, so pagination is exhausted on the
first page (the page size is 100, not 50). `gh pr list --state open` returned no
pull requests, and the latest `main` commit `049f45b2` was green for Tests,
Benchmarks, CSharpier, and Pages.

Gameplay-impact ranking keeps Lua-visible semantics first, then host API shape,
Unity compatibility, and throughput. The remaining A5 call-throughput gate is
still the largest measured gap, and the A1d value-layout study was already queued
as the next measurement-backed step. `LuaValue` was 32 bytes on 64-bit targets:
a 16-byte `LuaNumber` payload, an 8-byte reference, the type tag, and padding.

## Slice

- `LuaValue` now stores the raw 64-bit number payload plus an integer/float flag
  instead of the full 16-byte `LuaNumber`. The struct is 24 bytes on x64 (32
  before) while preserving every IEEE-754 bit pattern, signed zero, NaN payload,
  and the Lua 5.3+ integer/float subtype. `LuaNumber.RawBits` and
  `LuaNumber.FromRawBits` are the only new internal helpers; no public signature
  changed and no `Unsafe` dependency was added.
- Ordinary Lua returns take an in-loop fast path when the frame has no close
  blocks, continuation, error handler, discard flag, operator-result adjustment,
  yield boundary, or tuple/yield/tail result. It performs the same pop, crop,
  push, and frame return as `ExecRet` without the cold branches and `try/finally`.
- `CallStackItem.Reset` clears only the leading local-scope slots used since the
  scope was last cleared, tracked by a high-water mark. Tail-call frame reuse can
  run several functions on one scope, so the mark grows across reuses and the
  full used range is still cleared before the frame is cached. Pooled array
  capacity beyond that range is already zero from the previous full clear.

No Lua-visible behavior changed. Debugger locals, close-variable ordering,
tail-call reuse, coroutine unwind, error decoration, and sandbox limits keep their
existing paths.

## Measurements

Same host, Linux x64, Release, pinned to one core, `Process.TotalProcessorTime`
rather than wall time. Three alternating baseline/branch rounds; exact comparison
benchmark scripts (`fib(30)`, `move(4)` × 1000). NLua is measured in the same
session on the same pinned core.

| Scenario | Main CPU | Branch CPU | Change | NLua CPU | Main ratio | Branch ratio |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `fib(30)` | 536.0–554.6 ms | 377.1–381.8 ms | **-30.1%** | 52.2–53.2 ms | 10.2–10.5x | **7.1–7.3x** |
| Tower of Hanoi (1000 × `move(4)`) | 6.93–7.17 ms | 5.35–5.46 ms | **-23.7%** | 0.70–0.72 ms | 9.9–10.2x | **7.6–7.8x** |

Attribution (paired CPU runs):

| Change | `fib(30)` | Hanoi |
| --- | ---: | ---: |
| In-loop ordinary return | ~1–3% | ~1–2% |
| 24-byte `LuaValue` on top | ~22–23% | ~22–23% |
| Local-scope high-water clear | ~4% | ~2.5% |

`fib(30)` allocates 0 B before and after. The full allocation budget suite,
including `ScriptConstructionRetainsLessThanTheA5Budget` and
`HotPathsStayWithinDocumentedAllocationBudgets`, passed unchanged.

## Verification

- `./scripts/test/quick.sh` — **16,862 passed, 0 failed**.
- `LuaValueTUnitTests` — 24/24, including every integer extreme, signed zero,
  infinities, ordinary and explicit NaN payloads, and the `<= 24` byte layout
  guard, plus the Lua 5.3–5.5 fixture across three versions.
- Focused suites: `Numeric` 710/710, `TailCall` 132/132,
  `CallStackItemPool` 18/18, `Debug` 768/768, `ValueSlot` 59/59.
- Lua corpus with reference interpreters:
  - 5.1: 1,074 match / 237 both-error / 0 mismatch. The two `DoFile*`
    both-error signatures differ from the ratchet only by the absolute worktree
    root (`/tmp/opencode/...` vs `<repo>`); the same two fixtures match the
    baseline when run from `/workspaces/NovaSharp` (issue
    [#165](https://github.com/Ambiguous-Interactive/NovaSharp/issues/165)).
  - 5.2: 864 / 179 / 0
  - 5.3: 1,051 / 293 / 0
  - 5.4: 1,173 / 302 / 2 — the two pre-existing
    `TableLibraryIndexedAccessTUnitTests` and `ValueSlotSemanticsTUnitTests`
    mismatches reproduce identically on unmodified `main`.
  - 5.5: 1,226 / 314 / 0
  The new `LuaValueTUnitTests` fixture ran under reference Lua 5.3, 5.4, and 5.5
  and NovaSharp with matching empty output and exit code 0.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
- `python3 scripts/quality/test_build_gates.py` — 15/15 passed.
- `dotnet tool run csharpier check .` — 868 files clean.
- `bash ./scripts/dev/pre-commit.sh` — clean.

## Remaining

The A5 2–3x NLua gate remains open at ~7.1x and ~7.7x. The compact value removed
the largest per-value copy cost; the next measured targets are the compact
hot/cold call frame (or a depth-owned frame array) and packed instruction/chunk
storage. Frame reset plus `ReturnCallFrame` bookkeeping is now the largest
identifiable per-call cost in the CPU profile.
