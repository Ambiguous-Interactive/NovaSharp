# Session 283 — integer fast paths for the dispatch hot spots

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)).
The slice keeps Lua semantics identical while removing `LuaNumber` wrapper
construction and repeated subtype checks from the hottest numeric opcodes.

## Backlog and CI review

- Open issues: 127 across three cursor pages (50 + 50 + 27; page 4 empty),
  unchanged from session 282. No open pull requests.
- `main` CI was green at `ce7b5580` (CSharpier, Tests, Benchmarks, Pages).
- Highest gameplay-impact open issues remain the host-process crashes and
  semantic divergences (`__tostring` through `pcall`/`string.format`, `__mode`
  weak tables, table-constructor order, the CLI abort, the `io.open` matrix).
  They stay queued behind the active quality/perf lanes.

## Investigation

Two #307/#416 experiments were built and dropped with data:

- Depth-owned call frames (one frame per recursion depth, no rent/return
  publication) were neutral to slower: paired `fib(30)` medians 297.7–298.6 ms
  base vs 288.5–304.1 ms with the prototype; Hanoi stayed within noise. The
  per-processor retained-frame cache already keeps local scopes warm, so the
  prototype only spread hot state over more depth-indexed frames. Recorded on
  [#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307).
- Shrinking `Instruction` from 48 to 40 bytes by sharing the debug-name and
  symbol-list reference saved 8,880 B per `Large` cold load (275,324 →
  266,444 B) but was consistently slower on the dispatch loop (`fib(30)`
  median 285.6 ms → 293.8 ms across eight alternating pairs, both the
  union-slot and object-field forms). Dropped; the survivor target stays in
  [#416](https://github.com/Ambiguous-Interactive/NovaSharp/issues/416).

## Change

- `LuaValue.IntegerPayload` exposes the raw 64-bit integer payload for VM fast
  paths; it is valid only after `IsInteger` (the number constructor is the only
  writer of the subtype flag).
- `Processor.UsesIntegerArithmetic` centralizes the invariant "both operands are
  integers and the profile keeps integers as integers" and resolves the
  compatibility version in one place. Lua 5.1/5.2 keep the float-only path.
- `ForLoop` reads the installed integer counter and step/index payloads
  directly instead of rebuilding three `LuaNumber` wrappers per back edge.
- `Add`, `Sub`, `Mul`, `Mod`, and `FloorDiv` gained integer fast paths that
  reproduce the existing wrapping, zero-divisor, and `mininteger / -1` rules.
  `Mod`/`FloorDiv` still pop both operands before a zero-divisor throw.
- The integer `%` and `//` kernels moved into `LuaIntegerHelper`, and
  `LuaNumber` now calls the same kernels, so a future reference-Lua quirk fix
  cannot diverge between the VM and the library path.
- `Less` and `LessEq` compare integer payloads directly; mixed int/float
  comparisons and metamethod fallbacks are unchanged. The shared gate resolves
  the `Latest` alias so `<` and `<=` always agree.
- `IntegerFastPathTUnitTests` pins the full integer branch set (wrapping,
  `mininteger // -1`, `mininteger % -1`, `math.mininteger` divisors, `<=`) and
  a discriminating Lua 5.1/5.2 script using integer-valued operands derived from
  lengths (`#"abc" % #""`): the float-only profile returns NaN, while removing
  the gate raises `n%0`. A verifier mutation confirmed the old literal-based
  case did not observe the gate because 5.1/5.2 parse numeric literals as
  floats; the length-derived case fails (`false,false`) with the gate removed.
- No bytecode, host API, debugger contract, allocation layout, or Lua-visible
  behavior changed.

## Measurements

`scratch/CpuProbe` (facade `LuaEngine.Compile`/`LuaChunk.Run`,
`Process.TotalProcessorTime`), pinned to the two least-busy CPUs, 1.5 s
warm-up, 6 × 0.1 s best-of, alternating base (`ce7b5580`) and branch binaries
in one session. The host was noisy, so the table reports paired per-workload
medians of six pairs; two workloads were re-run with ten rounds per build.

| Workload | Base → branch median | Δ |
| --- | --- | ---: |
| `FibonacciRecursive` | 302.3 → 237.1 ms | −19% |
| `TowerOfHanoi` (1000 moves) | 5.31 → 4.22 ms | −14% |
| `TableIntFillIter` | 506.5 → 371.9 µs | −26% |
| `EightQueens` | 829 → 701 µs | −16% |
| `SpectralNorm` | 15,510 → 13,454 µs | −16% |
| `TableStringKeyLookup` | 956 → 840 µs | −16% |
| `NumericLoops` | 947 → 891 µs | −5% |
| `NBody` | 1,810 → 1,753 µs | −5% |
| `TableMutation` | 47.0 → 45.4 µs | −6% |
| `StringFormat` | 496.8 → 493.6 µs | −1% |
| `CoroutinePingPong` | 197.6 → 194.0 µs | −2% |
| `StringMixed` | neutral | ~0% |
| `TableInsertRemove` | 596.9 → 607.2 µs | +1.7% |

Same-run NLua ratios after the change: `fib(30)` 4.7x (was ~5.4x), Hanoi 5.8x
(was ~6.1x), `TableIntFillIter` 7.7x, `EightQueens` 4.9x, `NumericLoops` 4.5x.
The final measurement rebuilds `ce7b5580` in a detached worktree and swaps its
interpreter assemblies into the same probe binary, so base and branch differ
only in the runtime DLL.
The Phase A5 2–3x gate remains open; the remaining cost is still the dispatch
loop rather than frame or arithmetic wrapper traffic. The tiny
`TableInsertRemove` delta is within host noise and table churn, not the fast
paths (it has no integer arithmetic on its inner path).

## Validation

- `dotnet build src/NovaSharp.sln -c Release` — clean (0 warnings, 0 errors)
  and full TUnit suite: 17,106 tests passed, including the new
  `IntegerFastPathTUnitTests` (3 Lua versions of the integer test and 2 of the
  float-only test).
- New fixtures `IntegerFastPathTUnitTests/*.lua` verified against reference
  `lua5.1`–`lua5.5` and added to the corpus manifest. The 5.1/5.2 fixture uses
  length-derived integer operands so its output differs if the float-only gate
  is removed (`#"abc" % #""` succeeds as a float modulo; it would raise `n%0`).
- Lua comparison corpus 5.1–5.5: 5.1 236, 5.2 178, 5.3 292, 5.4 302, 5.5 314
  both-error entries; zero new mismatches. 5.4 reproduces only the two known
  devcontainer reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 package
  builds; runtime payload stays 4 DLLs / 4.2 MB.
- `dotnet tool run csharpier format` on the changed files — clean.
- An adversarial review compared 600 random expressions, 1,213 boundary
  operations, and 4,913 numeric-for control triples against `ce7b5580` and
  `lua5.1`–`lua5.5`; no divergence was found in the changed paths. It flagged
  the pre-existing Lua 5.3 zero-step divergence tracked by
  [#324](https://github.com/Ambiguous-Interactive/NovaSharp/issues/324), which
  this slice does not touch.

## Residual

- A5 next levers: a dispatch-loop slice with a fresh profile signal (the
  wrapper-construction and frame-lifecycle levers are now measured out), or
  A4.5 specialized arithmetic/global caching.
- The 48 → 40-byte `Instruction` survivor reduction needs a different layout
  that does not regress the dispatch loop; the allocation win is recorded in
  [#416](https://github.com/Ambiguous-Interactive/NovaSharp/issues/416).
