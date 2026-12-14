# Session 285 — fewer dispatch-loop instructions for calls and branches

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
with compiler emission and one VM fusion that remove instructions from the
dispatch loop without changing Lua behavior. Closes
[#388](https://github.com/Ambiguous-Interactive/NovaSharp/issues/388).

## Backlog and CI review

- Open issues: 128 across two pages (100 + 28; page 3 returned 0). No open pull
  requests. `main` CI was green at `461f8f18` (CSharpier, Tests, Benchmarks,
  Pages).
- Highest gameplay-impact issues remain the host-process crashes and semantic
  divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  `__mode` weak tables ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)), the
  CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  and the `io.open` mode matrix ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)).
  They stay queued behind the active A5/perf lane.

## Change

1. **`and`/`or` left operands adjust at the jump (#388).** #384 compiled both
   operands through `CompileScalar`, emitting a `Scalar` dispatch after a call
   or `...` even when the short-circuit jump made the left operand the result.
   `BinaryOperatorExpression` now compiles the left operand unadjusted;
   `ExecShortCircuitingOperator` stores the already-computed scalar back into
   the peeked slot only when that value is a tuple or void (the multi-value
   cases the Scalar adjusted), so ordinary scalar operands keep their previous
   path. The right operand keeps its adjustment.
2. **No fall-through `Jump` after a last `if` block without an `else`.**
   `IfStatement` no longer emits the unconditional jump whose target is the next
   instruction. The `Jf` target now points directly at the instruction after the
   block. `else`/`elseif` chains keep every jump that skips a later block.
3. **Function-entry `Meta` fuses with `BeginFn`.** Every Lua closure call enters
   at its `Meta` instruction, which only carries reflection/debug metadata for
   the function. When no debugger is attached and instruction accounting is off,
   the `Meta` dispatch now executes `BeginFn` and its conventional `Args` in the
   same iteration. The existing `BeginFn`+`Args` fusion moved into a shared
   inlined helper so the un-fused path is unchanged. A debugger still observes
   `Meta` and `Args` as separate steps, and a sandbox budget still charges them
   separately.

No bytecode-visible output, host API, allocation layout, or Lua behavior
changed for the first fold beyond one fewer instruction. The binary dump format
is unchanged; only the instruction sequence is shorter.

## Deterministic dispatch evidence

Wall clock on this shared host was unusable (see below), so the decision metric
is the number of dispatched instructions.

Exact counts come from bisecting a sandbox `MaxInstructions` budget: the minimal
limit that completes a script is exactly the number of instructions the loop
dispatched. The probe runs the same Lua file on saved base and branch binaries.

| Workload | Base dispatches | Branch dispatches | Δ |
| --- | ---: | ---: | ---: |
| `andor` (`one(i) or 0` + `one(i) and one(i)`, 1,000 iterations) | 41,043 | 39,043 | **−4.87%** |
| `ifloop` (`if i % 7 == 0 then ... end`, 1,000 iterations) | 8,889 | 8,747 | **−1.60%** |
| `fib(20)` (entry/if/and-or folds) | 306,490 | 306,490 | 0% |

`fib(20)` is unchanged under the budget because a sandbox disables both runtime
fusions by design, and the removed `if` jump is dead on that path (the
then-branch returns). Counting the normal, un-metered schedule for `fib(30)`:

- Calls = 2,692,537; leaves = 1,346,269; internal nodes = 1,346,268.
- Base: 8 dispatches per leaf and 18 per internal node = 35,002,976.
- Branch: one Meta/BeginFn/Args dispatch per call instead of two = 7 per leaf
  and 17 per internal node = 32,310,439.
- **−2,692,537 dispatches (−7.69%).**

A temporary trace build incremented a counter in the `Meta` fusion branch; four
`fib(30)` executions reported 10,770,152 fusions (2,692,538 per run, matching the
call count; the trace was removed before the final build). The if-jump
elimination is exercised by `ifloop` and by tower-style code where the
then-branch falls through; the and/or fold by the `andor` loop.

## Wall-clock probes

The pinned A/B protocol (`DOTNET_TieredCompilation=0`, two least-busy CPUs,
alternating saved binaries, best of seven rounds) ran ABBA-ordered pairs to
cancel drift. In the one quiet window of the session:

| Workload | Pairs | Δ median | Δ mean |
| --- | ---: | ---: | ---: |
| `TowerOfHanoi` | 4 | −0.80% | −1.89% |
| `NumericLoops` | 4 | −3.38% | −3.42% |
| `FibonacciRecursive` | 4 | −0.46% | +0.05% |
| `andor` probe | 4 | −0.24% | +0.23% |

The host was 54–76% busy on every CPU for the rest of the session; a null arm
(same binary on both sides) produced per-pair deltas from −13.3% to +6.4% on
`FibonacciRecursive`, so those wall numbers cannot resolve a low-single-digit
effect. The dispatch counts above are deterministic and are the gate; a clean
wall capture is a follow-up under the deterministic harness in
[#248](https://github.com/Ambiguous-Interactive/NovaSharp/issues/248).

Rejected experiments (recorded so they are not retried blindly): larger
instruction pages (8 → 32) measured −2% to −2.5% on `fib` and +0.5% on Hanoi in
one window and were dropped as below the noise floor with a memory cost;
caching the current instruction page; deferring single-pop stack clears (−4.3%
`fib`); and runtime push-run fusion of `Local`/`UpValue`/`Literal` (−4.0%
`fib`). The last two show this VM's dispatch prologue is already cheaper than
the helper paths those changes added.

## Validation

- New `CompilerDispatchFoldingTUnitTests` (5 tests, all five Lua versions):
  and/or left call has no `Scalar` before `JtOrPop`; no-`else` `if` has no
  unconditional `Jump`; the `else` form keeps its jump; `Meta` is still visited
  by a bytecode-stepping debugger (positive control for the fusion guard); and
  the fixture runs.
- New fixture
  `CompilerDispatchFoldingTUnitTests/FoldedDispatchPreservesResults.lua` prints
  `1|1|1|fallback|18|20` under `lua5.1`–`lua5.5`; corpus regenerated to 2,231
  snippets.
- `./scripts/test/quick.sh` — 17,152 passed, 0 failed, 0 skipped.
- Lua comparison corpus: 5.1, 5.2, 5.3, and 5.5 match reference exactly
  (5.1 1120/236, 5.2 917/178, 5.3 1108/292, 5.5 1288/314 pass/fail on both
  engines). 5.4 reproduces only the two known devcontainer reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 package
  builds.
- `dotnet tool run csharpier format` on the changed files — clean.

## Residual

- The dispatch-prologue instrument from the quality platform
  ([#248](https://github.com/Ambiguous-Interactive/NovaSharp/issues/248)) is
  still the missing piece for wall-clock gates on noisy hosts; this session used
  a bisection trick that only works under a sandbox budget, so runtime fusions
  cannot be counted that way.
- Runtime push fusion and cached instruction pages were measured negative and
  are not pursued further.
- The remaining A5 lever is still the plain/instrumented loop split
  (register pressure in `ProcessingLoopCore`), not more per-opcode wrappers.
