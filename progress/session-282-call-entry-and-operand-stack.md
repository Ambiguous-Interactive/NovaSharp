# Session 282 — call-entry dispatch fusion and leaner operand stack

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the call/dispatch slice of
[#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307). The
slice removes one dispatch per Lua function call and trims the value-stack
traffic for binary arithmetic, without changing Lua-visible behavior, bytecode,
or host APIs.

## Backlog and CI review

- Open issues: 127 across three cursor pages (50 + 50 + 27, page 4 empty,
  `hasNextPage: false`). No open pull requests. `main` CI was green on
  `123ce460` (CSharpier, Tests, Benchmarks, Pages, Lua comparison on all five
  versions/platforms).
- Highest gameplay-impact open issues remain the host-process crashes and
  semantic divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  `__mode` weak tables ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)),
  the CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  and the `io.open` mode matrix
  ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)).
  They stay queued behind the active quality/perf lanes.

## Investigation

The A5 profile still attributes almost all `fib(30)` time to
`ProcessingLoopCore`. Two candidate dispatch changes were measured and
dropped:

- Fusing `Local; Literal; <arithmetic>` in one dispatch was neutral on
  `FibonacciRecursive` and consistently slower on `TowerOfHanoi`; the extra
  pattern check on every local read cost more than the saved dispatch.
- Doubling the instruction page size (`PageShift` 3 → 4) was neutral in
  deterministic A/B and raises small-chunk retention, so it was reverted.

## Change

- `OpCode.BeginFn` now executes the immediately following `Args` instruction
  in the same dispatch when no debugger is attached and no instruction
  accounting (auto-yield or sandbox budget) is active. The instruction pointer
  advances before `Args` binds, so an error still reports the `Args` line.
  Every compiled function body starts with this pair, so normal calls save one
  loop iteration, debugger check, budget check, and instruction fetch.
- `FastStack<T>.ReplaceTop` replaces the top operand in place. `Add`, `Sub`,
  `Mul`, `Div`, and `Power` now pop the right operand, peek the left operand,
  and replace it with the result instead of popping both and pushing a new
  value. The metamethod/error paths pop the left operand before entering the
  shared fallback, preserving the old stack shape. `Mod` and `FloorDiv` keep
  the pop-both/push shape because integer zero-divisor errors are raised while
  evaluating the result; the follow-up review fix below covers that case.
- `OpCode.Jf` tests Lua truthiness inline; the `JumpBool` helper was removed.
- Non-tail Lua-to-Lua calls pass the call instruction's `SourceCodeRef`
  directly instead of re-fetching the previous instruction for the frame.

No bytecode, host API, debugger contract, allocation layout, or Lua-visible
behavior changed. Instruction-budget and debugger paths keep the separate
`BeginFn`/`Args` instructions so stepping and exact accounting are unchanged.
Most function bodies emit the adjacent pair; zero-parameter functions and
environment-prologue functions skip it, so the fusion checks the next opcode
rather than assuming the pair.

## Measurements

`scratch/CpuProbe` (facade `LuaEngine.Compile`/`LuaChunk.Run`,
`Process.TotalProcessorTime`), pinned to the two least-busy CPUs (9,10),
1.5 s warm-up, 10 × 0.1 s best-of per build, alternating base (`main` at
`123ce460`) and branch binaries in one session. `fib(30)` and the exact
1,000 × `move(4)` Hanoi workload.

Deterministic fully optimized mode (`DOTNET_TieredCompilation=0`):

| Pair | fib base µs | fib branch µs | Δ | Hanoi base µs | Hanoi branch µs | Δ |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 297,599 | 290,885 | −2.3% | 4,560.4 | 4,563.0 | +0.1% |
| 2 | 293,328 | 287,814 | −1.9% | 4,602.3 | 4,552.3 | −1.1% |
| 3 | 302,459 | 290,057 | −4.1% | 4,765.9 | 4,564.0 | −4.2% |
| 4 | 299,127 | 287,433 | −3.9% | 4,573.8 | 4,596.4 | +0.5% |
| 5 | 293,033 | 287,140 | −2.0% | 4,528.1 | 4,611.5 | +1.8% |
| Paired median | | | **−2.3%** | | | **+0.1%** |

Tiered production mode:

| Pair | fib base µs | fib branch µs | Δ | Hanoi base µs | Hanoi branch µs | Δ |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 295,657 | 283,359 | −4.2% | 4,638.9 | 4,631.9 | −0.2% |
| 2 | 286,119 | 280,536 | −2.0% | 4,612.6 | 4,612.6 | 0.0% |
| 3 | 290,181 | 284,181 | −2.1% | 4,859.4 | 4,562.8 | −6.1% |
| 4 | 284,835 | 282,577 | −0.8% | 4,547.4 | 4,500.4 | −1.0% |
| 5 | 285,090 | 280,905 | −1.5% | 4,579.1 | 4,660.6 | +1.8% |
| Paired median | | | **−2.0%** | | | **−0.2%** |

Every fib pair favored the branch in both modes; Hanoi stayed within host
noise. A broad tiered pass over `NumericLoops`, `BinaryTrees`, `EightQueens`,
`NBody`, and `TableStringKeyLookup` found no repeatable regression
(`NumericLoops` moved −1.6% and −2.3% across two pairs). Same-run final ratios
are about 5.15x NLua for `fib(30)` and 5.89x for Hanoi.

## Verification

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh` — 17,092 passed, 0 failed, 0 skipped.
- Focused suites: `CallArgumentLayoutFastPath` 15/15, `CallStackItemPoolReuse`
  37/37, `NonTailCallFastPath` 5/5, `ScriptCall` 595/595,
  `SandboxInstructionLimit` 38/38, `ProcessorDebugger` 39/39,
  `CoroutineLifecycle` 126/126, `AllocationBaseline` 8/8.
- New fixture
  `CallArgumentLayoutFastPathTUnitTests/FunctionEntryBindsParametersAcrossCallShapes.lua`
  covers fixed, missing, extra, and nil arguments, tuple-expanded varargs,
  recursion, tail calls, method calls, and coroutine entry/resume; it matches
  reference Lua 5.1–5.5. Corpus regenerated (2,225 → 2,226 snippets).
- Lua fixture comparison 5.1–5.5: zero mismatches on 5.1, 5.2, 5.3, 5.5;
  5.4 reproduces only the two known devcontainer reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 package
  builds; runtime payload stays 4 DLLs / 4.2 MB.
- `dotnet tool run csharpier format` on the changed files — clean.
- One-result calls still allocate 0 B; the existing allocation-baseline gates
  passed unchanged.

## Follow-up review fix

The adversarial review found that integer `//0` and `%0` throw while evaluating
the `ReplaceTop` argument, so the left operand stayed on the value stack until
error unwinding. That changed the debugger `VStack` snapshot and could deny an
`xpcall` message handler room under an exactly tight stack ceiling. The fix
keeps `Mod`/`FloorDiv` on pop-both/push, and
`IntegerArithmeticErrorStackTUnitTests` pins that a failed operation releases
both operands (red on the merged code, green after the fix). The entry-fusion
comment was also corrected: zero-parameter and environment-prologue functions
do not emit the adjacent `Args`.

## Residual

- The A5 exit gate remains open at roughly 5.15x / 5.89x NLua. The next frame
  lever is [#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307)'s
  depth-owned frame ownership, now that entry dispatch, argument binding, frame
  reset, and return inlining have each been sliced.
- Runtime fusion of `Local; Literal; <arithmetic>` and larger instruction pages
  were measured and dropped; do not retry without a new profile signal.
- Cold-load survivor work stays in
  [#416](https://github.com/Ambiguous-Interactive/NovaSharp/issues/416) and
  [#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401).
