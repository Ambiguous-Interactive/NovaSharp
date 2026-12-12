# Session 276 — direct fixed-argument binding and cached instruction list

Follow-up to Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the session 275 call-path profile. The slice attacked the largest
identifiable cost left after `Args` direct slot binding: the per-call
`VmCallArguments` construction even when the call has no varargs and no trailing
expanded tuple, plus repeated `ByteCode.Code` property walks in instruction
dispatch and hot helpers.

## Backlog review

The open-issue inventory read 124 issues across three cursor pages
(`hasNextPage: false`): quality-platform Wave 1 (#242/#248/#250–#255/#259/#271),
Phase A5/A6 performance (#108/#307/#401/#404), Unity/interop (#294/#339/#343/#344),
and the Lua parity/io backlog. The session prioritized the active PLAN `Now`
Phase A5 call path because it is the measurable gameplay hot path; the
`StringMixed` benchmark-baseline refresh (#403) and A6 first-run execution
(#404) remain queued.

## Profile of `main`

`dotnet-trace` sample profile of `FibonacciRecursive` (default tiered runtime,
engine construction excluded, 12 measured rounds). Percentages are sampled
thread time; `ProcessingLoopCore` includes all inlined opcode handlers.

| Frame | Share |
| --- | ---: |
| `ProcessingLoopCore` (dispatch and inlined handlers) | 82.4% |
| `ExecArgs` | 8.3% |
| `ReturnCallFrame` | 2.0% |
| `CallStackItem.Reset` + reference-bearing `Array.Clear` | 2.1% combined |
| `ExecBeginFn` | 0.6% |
| `RentCallFrame` | 0.2% |

The frame rent/return/reset lifecycle is now under 3% of fib, so the depth-owned
frame experiment in [#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307)
has a small remaining ceiling; the argument-view construction inside `ExecArgs`
was the larger lever.

## Change

- `ExecArgs` binds arguments directly from the value-stack span when the
  function has no varargs and the final stored argument is not a tuple or void.
  The general `VmCallArguments` path remains for varargs and expanded tails, so
  tuple/void arity adjustment is unchanged.
- `Processor` caches the root chunk's instruction list in `_code`; the main loop
  and `GetCurrentSourceRef`/`IsTailCallReturnSite` read it without re-walking the
  `ByteCode.Code` property on every dispatch. The list is append-only, so
  later `load` additions remain visible.
- No host API, bytecode format, debugger contract, or allocation behavior
  changed.

## Measurement

CPU A/B with `scratch/CpuProbe` (facade `LuaEngine.Compile`/`LuaChunk.Run`,
`Process.TotalProcessorTime`), pinned to the two least-busy CPUs (5,9), 1.5 s
warm-up, 10 × 0.5 s best-of per build (8 × 0.5 s tiered), alternating base
(`main` at `8da25e1f`) and branch binaries in one session. `fib(30)` and the
exact 1,000 × `move(4)` Hanoi workload.

Deterministic fully optimized mode (`DOTNET_TieredCompilation=0`):

| Pair | fib base | fib branch | Δ | Hanoi base | Hanoi branch | Δ |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 325,601 µs | 298,496 µs | −8.3% | 4,876.4 µs | 4,635.7 µs | −4.9% |
| 2 | 365,320 µs | 320,878 µs | −12.2% | 4,806.7 µs | 4,584.7 µs | −4.6% |
| 3 | 335,133 µs | 294,349 µs | −12.2% | 4,813.4 µs | 4,965.5 µs | +3.2% |
| 4 | 327,619 µs | 291,490 µs | −11.0% | 4,848.9 µs | 4,650.2 µs | −4.1% |
| Paired median | | | **−11.6%** | | | **−4.4%** |

Tiered production mode (8 × 0.5 s best-of):

| Pair | fib base | fib branch | Δ | Hanoi base | Hanoi branch | Δ |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 335,289 µs | 304,232 µs | −9.3% | 4,868.8 µs | 4,551.2 µs | −6.5% |
| 2 | 311,265 µs | 286,079 µs | −8.1% | 4,781.9 µs | 4,825.2 µs | +0.9% |
| 3 | 309,934 µs | 285,286 µs | −8.0% | 6,009.6 µs | 5,692.9 µs | −5.3% |
| Paired median | | | **−8.1%** | | | **−5.3%** |

All fib pairs favored the branch. Hanoi paired deltas were −6.5%, +0.9%, and
−5.3% (median −5.3%, neutral to favorable); the host was under a load average
of 14–19 during the session, so the paired deltas are the signal and absolute
times should not be compared across runs.

Incremental attribution: the `ExecArgs` fast path alone measured −5.1% to −8.0%
fib across four 10-round pairs (4/4 favorable) and neutral Hanoi; the `_code`
cache added a further −3.0% to −10.2% fib (4/4 favorable) and neutral-to-small
Hanoi. One-result call allocation stayed 0 B (the existing allocation gate
passed); the probe reports the same 160 B per chunk run as the base.

## Verification

- `./scripts/build/quick.sh --all` — 0 warnings.
- `./scripts/test/quick.sh` — 17,053 passed, 0 failed.
- `CallArgumentLayoutFastPathTUnitTests` and `ScriptCallTUnitTests` (595
  tests) — passed.
- Lua corpus 5.1, 5.2, 5.3, 5.5 — all comparable fixtures match.
- Lua 5.4 — only the two known devcontainer 5.4.4 reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`); NovaSharp output is
  unchanged from the pre-session capture.
- `FixedAndVarargParametersBindLeadingArguments.lua` now covers exact fixed
  arity, a single fixed parameter with a value, explicit nil, and a missing
  argument in addition to the existing missing/extra/tuple/void/vararg cases;
  it matches reference Lua 5.1–5.5 byte for byte.
- `./scripts/packaging/build-unity-package.sh` — package built for the
  netstandard2.1 Unity lane; no new allocation, reflection, or unsafe code.

## Residual

- `ExecArgs` remains measurable for varargs and expanded-tail calls. A cached
  per-function parameter layout (or fusing `BeginFn` + `Args`) is the next
  argument-binding candidate if profiling still ranks it above the dispatch
  loop.
- Frame lifecycle (rent/return/reset and local-scope clearing) is under 3% of
  fib. [#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307)'s
  depth-owned frame experiment remains a bounded candidate, not the next lever.
- The A5 exit gate remains open: fib/Hanoi are still roughly 5–6x NLua on this
  host. Planned order is now A2 instruction packing, matching `PLAN.md`.
