# Session 275 — direct argument-slot binding

Follow-up to Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the call-frame profile in
[#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307). The goal
was the next measured call-path cost after the 24-byte `LuaValue` and
owner-held frame cache. The slice replaced the per-parameter `AssignLocal`
round trip in `Args` with direct local-slot binding, and re-measured the frame
reset/clearing candidate that #307 left open.

## Profile of `main`

`dotnet-trace` sampled thread time on `FibonacciRecursive` (2,443 ms inside
the measured executions, engine construction excluded). Managed self-time:

| Frame | Share |
| --- | ---: |
| `ProcessingLoopCore` (opcode dispatch and inlined handlers) | 77.3% |
| `ExecArgs` | 6.0% |
| `ReturnCallFrame` | 2.9% |
| `CallStackItem.Reset` | 0.6% |
| `FastStack<LuaValue>.RemoveLast` | 0.3% |

Inclusive: `ReturnCallFrame` 5.4%, `CallStackItem.Reset` 1.7%, and
`SpanHelpers.ClearWithReferences` 1.1%. Most of `ExecArgs` was repeated
`_executionStack.Peek()`, `ToBeClosedIndices` lookup, and generic
`ValueSlot.Assign` work for every parameter, even though the frame is already
the execution-stack top and function parameters cannot be to-be-closed.

## Change

`ExecArgs` now:

- finds the trailing `...` symbol once instead of testing every parameter;
- reads the leading fixed arguments through a contiguous span when the last
  argument is not an expanded tuple;
- writes parameters directly into the frame's `LocalScope` slots; and
- builds the varargs tuple from the remaining arguments without re-entering
  `AssignLocal`.

The compiler still emits the same `Args` instruction and symbol order. No host
API, bytecode format, debugger contract, or allocation behavior changed.

## Measurement

CPU A/B with `scratch/CpuProbe` (facade `LuaEngine.Compile`/`LuaChunk.Run`,
`Process.TotalProcessorTime`), pinned to CPUs 2–3, 3 s warm-up, best of
8 × 0.6 s per build, alternating base (`main`) and branch binaries in one
session on the same host. `fib(30)` and the exact 1,000 × `move(4)` Hanoi
workload.

Deterministic fully optimized mode (`DOTNET_TieredCompilation=0`, the closest
available signal for Unity's AOT lanes):

| Pair | fib base | fib branch | Δ | Hanoi base | Hanoi branch | Δ |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 370,971 µs | 358,406 µs | −3.4% | 5,741.5 µs | 4,926.0 µs | −14.2% |
| 2 | 380,854 µs | 356,020 µs | −6.5% | 5,719.8 µs | 5,183.0 µs | −9.4% |
| 3 | 402,512 µs | 354,177 µs | −12.0% | 6,103.3 µs | 4,980.5 µs | −18.4% |
| 4 | 358,045 µs | 353,613 µs | −1.2% | 5,769.2 µs | 5,045.2 µs | −12.5% |
| Median | 375,912 µs | 355,098 µs | **−5.5%** | 5,755 µs | 5,013 µs | **−12.9%** |

Every pair favored the branch. Tiered production mode (5 s warm-up, same
protocol) was neutral on fib (median 340,702 → 339,352 µs, −0.4%; pairs
−5.8%, −0.4%, +5.0%) and positive on Hanoi (median 5,302 → 5,161 µs, −2.7%;
pairs −1.8%, +4.0%, −12.5%). The tiered spread is the host's run-to-run noise;
no pair regressed outside it. Same-run NLua ratios on the branch were 6.58x
(fib) and 5.82x (Hanoi); the host's absolute times moved by up to ~8% between
sessions, so compare the paired deltas above, not the headline times.

Skipping `frame.Reset()` in the retained-frame path (measurement only) gave no
repeatable gain in the clean pair (no-reset 334,065 µs vs reset 329,918 µs;
the second pair was host-contended). That confirms session 262's verdict that
#307 experiment 3 (skip cold-field reset) is not where the frame cost lives.

## Verification

- `./scripts/build/quick.sh --all` — 0 warnings.
- `./scripts/test/quick.sh` — 17,053 passed, 0 failed.
- `CallArgumentLayoutFastPathTUnitTests`, `ScriptCallTUnitTests` (595 tests),
  and `CloseAttributeTUnitTests` — passed.
- Lua corpus 5.1, 5.2, 5.3, 5.5 — all comparable fixtures match.
- Lua 5.4 — only the two known devcontainer 5.4.4 reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`); NovaSharp output is
  unchanged from the pre-session capture.
- New fixture `FixedAndVarargParametersBindLeadingArguments.lua` covers fixed
  and varargs binding, missing and extra arguments, trailing tuple expansion,
  trailing void, and contiguous varargs extras, and matches reference Lua
  5.1–5.5 byte for byte.
- One-result call allocations remain 0 B (the existing allocation gate
  passed), and the probe reports the same 160 B per chunk run as the base.

## Residual

- #307's depth-owned frame experiment is still open. This session measured
  frame reset/clearing and found it under 2% of fib; the next frame lever is
  ownership, not clearing.
- The A5 exit gate remains open: fib/Hanoi are still roughly 6x NLua on this
  host. The next planned slice is #307's depth-owned frame experiment, then A2
  instruction packing, matching the order in `PLAN.md`.
- The new test uses a verbatim literal because the corpus extractor still
  matches the opening of a raw string as an empty regular string
  ([#266](https://github.com/Ambiguous-Interactive/NovaSharp/issues/266)); its
  fixture body therefore keeps the C# indentation like the neighbouring
  `CallArgumentLayoutFastPathTUnitTests` fixture.
