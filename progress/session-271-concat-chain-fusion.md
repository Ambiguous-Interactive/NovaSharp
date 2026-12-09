# Session 271 — Fused scalar concatenation chains

PLAN item: A6/A7 string performance. Follow-up:
[#398](https://github.com/Ambiguous-Interactive/NovaSharp/issues/398) tracks the
remaining `LuaState`/`LuaLBuffer` scaffolding in the pattern library.

Pull request: [#397](https://github.com/Ambiguous-Interactive/NovaSharp/pull/397).

## Inventory and baseline

The GitHub MCP `list_issues` call returned 100 open issues, then 21 on a second
page whose `hasNextPage` was false: 121 in all. There were no open pull requests,
so no dependency or draft PRs were waiting. `main` at `1b394b78` was green:
Tests, Benchmarks, CSharpier, and pages passed on push.

The goal named performance, architecture, and Unity compatibility. The PLAN's
next measured A6 step after session 270 (zero-copy pattern views) was the
`LuaState`/`LuaLBuffer` call scaffolding, then `..` chains. On this host the
pattern probe already matched reference Lua 5.4 (`StringPatternOps` 348–366 µs
against 352 µs), while `StringConcatChains` was 49.0–51.8 µs against 21.9 µs
(2.2–2.4x) and a fixed six-operand chain allocated four intermediate strings per
iteration. Concatenation was the larger remaining gap, so this session took the
`..`-chain slice.

## Slice

- **Scalar chains build once.** A right-associative `a .. b .. c` compiles to
  adjacent `Concat` instructions over contiguous stack operands. `ExecConcat`
  now detects the run when every operand is a string or number, builds the whole
  run with one `string.Concat` (3–4 operands) or one pooled `ZStringBuilder`
  (longer), removes the operands, pushes one result, and skips the folded pair
  instructions. A two-operand run still uses the existing
  `LuaValue.NewConcatenatedString`/ZString helper. Runs longer than 34 operands
  continue in another build.
- **Metamethod pairs stay pairwise.** If the current pair is not two
  strings/numbers, the handler leaves that pair and the following instruction
  stream alone and runs the original pairwise path, so `__concat` order, yields,
  error values, and traceback lines are unchanged. A scalar suffix of the same
  chain can still fuse once the metamethod result is on the stack. A fuzz matrix
  confirms the order against reference 5.1/5.3/5.5.
- **A debugger sees every Concat.** Fusion is disabled while a debugger is
  attached, matching the comparison-coercion elision rule in
  `PushComparisonResult`, so bytecode stepping still visits every folded pair.
- **Host controls keep exact accounting.** Fusion is also disabled while a
  sandbox instruction budget or an active `AutoYieldCounter` reads the loop's
  per-instruction counter. `MaxInstructions` and auto-yield therefore retain
  the pre-fusion instruction counts; the documented fused charge applies only
  when neither control is active.
- **Instruction accounting is documented.** `SandboxOptions.MaxInstructions`
  now says a scalar `..` chain is charged per fused build, not per pair.
- **Allocation gate.** `StringConcatChain` measures 256 six-operand builds and
  fails above 32 KiB; it measured 47,512 B before the fusion and 27,744 B
  (5.1/5.2) or 11,496 B (5.3–5.5) after it.

## Measurements

Same machine, Release, `main` at `1b394b78` against this branch. CPU is
`DOTNET_TieredCompilation=0 taskset -c 2,3`, three rounds of 0.6 s per build,
three alternating passes; each cell is the best round of that build.

| Probe | `main` | This branch | Delta |
| --- | ---: | ---: | ---: |
| `StringConcatChains` | 49.0–51.8 µs, 146,432 B/run | 40.3–42.6 µs, 138,240 B/run | −14% to −22% time, −8,192 B |
| `StringPatternOps` | 348–366 µs, 126,912 B/run | 320–363 µs, 121,536 B/run | −3% to −8% time, −5,376 B |
| `StringFormat` (control) | 502–528 µs, 30,376 B | 498–539 µs, 30,376 B | noise |
| `FibonacciRecursive` (control) | 368–379 ms, 160 B | 351–370 ms, 160 B | noise |
| `TowerOfHanoi` (control) | 5.67–5.85 ms, 160 B | 5.38–5.71 ms, 160 B | noise |
| `TableMutation` (control) | 49.9–50.6 µs, 6,688 B | 50.3–50.4 µs, 6,688 B | noise |

A fixed six-operand chain isolates the allocation effect from the growing
buffer that the benchmark loop itself creates:

| Probe | `main` | This branch |
| --- | ---: | ---: |
| `for i = 1, 256 do local text = "a" .. i .. "b" .. (i + 1) .. "c" .. "d" end` | 65.2 µs, 47,512 B/run | 55.1 µs, 11,496 B/run (−76% allocation) |

The branch now builds one result string per iteration instead of four
intermediates plus the result. `StringPatternOps` improves because its source
construction loop uses the same three-operand `..` shape. The new
`StringConcatChain` allocation gate locks this in at 32 KiB for the 256-iteration
probe: it measures 27,744 B/op on Lua 5.1/5.2 and 11,496 B/op on Lua 5.3–5.5,
against 47,512 B/op before the change.

## Verification

- **Full TUnit suite.** 17,035 passed, 0 failed.
- **Differential concat fuzz.** 600 generated expressions per version across
  literals, locals, calls returning one or two values, parenthesized groups,
  nested chains, tables with `__concat`, and tables without it. Reference 5.1,
  5.3, and 5.5 against NovaSharp: every result, every metamethod call log, and
  every concatenation error class matched. The only differences were the CLI's
  compatibility banner, pointer addresses in a deliberate table display, Lua
  5.1's pre-existing named-variable error wording, and its pre-existing
  `tostring(-0.0)` literal difference. Removing `-0.0` from the matrix gives 0
  mismatches.
- **Long chains.** A 100-operand chain matches reference 5.1/5.3/5.5
  (`192` bytes); a 1000-operand chain is built correctly by NovaSharp where
  reference Lua rejects the nesting level.
- **Lua fixtures.** `ConcatChainsMatchReference` covers the flat chain with
  versioned number formatting, explicit groups, nested chains, 40 operands,
  call adjustment, metamethod order, and the table-operand error. It passes
  reference Lua 5.1–5.5 locally, including the local 5.4.4 build.
- **Corpus comparison.** Running with the main checkout as the working
  directory (the ratchet baseline normalizes `/workspaces/NovaSharp` paths)
  gives zero mismatches and an unchanged both-error ratchet on 5.1 (236), 5.2
  (178), and 5.3 (292); 5.5 is zero mismatches in monitor mode (313 both-error).
  On 5.4 the only two mismatches remain
  `OperationsUseVersionedIndexingAndLength` and
  `GenericForClosingValueFollowsLexicalExitOrder`, where the local `lua5.4`
  (5.4.4) fails and CI's 5.4.7 passes, as in sessions 267–270.
- **Regression tests.** `BinaryOperatorExpressionTUnitTests.ConcatChainsMatchReference`
  runs the fixture on every Lua version; the fixture covers versioned number
  formatting, explicit groups, nested chains, a 40-operand run that exercises
  the block split, call adjustment, metamethod order, and the table-operand
  error. `BytecodeSteppingStillVisitsEveryConcatInstruction` fails without the
  debugger-attached guard (1 of 3 Concats visited) and passes with it.
- **Formatting and builds.** `./scripts/build/quick.sh --all` succeeds,
  CSharpier is clean on the changed files,
  `bash scripts/packaging/build-unity-package.sh` builds the netstandard2.1
  package, and `bash ./scripts/dev/pre-commit.sh` completes successfully.

## Adversarial review

The independent reviewer and the PR review bots found four classes of issues;
all are fixed in the branch.

- **Debugger-visible instructions.** The OpenAI review and CodeRabbit both
  noted that skipping folded `Concat` instructions breaks bytecode stepping.
  Fusion now requires `_debug.DebuggerAttached == null`, matching
  `PushComparisonResult`. `BytecodeSteppingStillVisitsEveryConcatInstruction`
  visits 1 of 3 Concats and fails when the guard is removed; it passes on all
  five versions with the guard.
- **Host-control amplification.** The independent reviewer measured that a
  34-operand chain would otherwise charge one instruction instead of 33 under
  `MaxInstructions`, and skip up to 32 auto-yield checkpoints. Fusion is now
  disabled whenever a sandbox instruction budget or an active `AutoYieldCounter`
  is in play, so both controls keep their exact pre-fusion accounting. A
  40-operand chain with `MaxInstructions = 50` fails with the guard and passes
  without it (the pairwise path needs about 100).
- **Allocation gate headroom.** The gate budget is 32 KiB on 5.1/5.2 and 16 KiB
  on 5.3–5.5, tightening the 5.3+ headroom from 2.85× to 1.42× while still
  catching the pairwise 47,512 B baseline.
- **Instruction accounting.** The OpenAI review found the 33/34 off-by-one and
  the claim that metamethod chains stay pairwise throughout. The docs now say
  one build covers 34 operands and scalar suffixes fuse. A 200-scalar chain
  with one `__concat` table measures 4.1–5.2 µs / 7,528 B against `main`'s
  26.3–27.6 µs / 156,264 B, so the mixed case is faster, not slower.
- **ZString.** The human reviewer questioned replacing the shared
  `NewConcatenatedString` helper. Reverted: it keeps ZString, and only the new
  fused path uses `string.Concat` for its 3–4 operand builds. The headline
  `StringConcatChains` delta remains 14–22% after the revert.
- **PLAN gate.** CodeRabbit noted the A6/A7 exit gate had been weakened to
  “target”; the hard `2–3x` / `5–10x` / `5x` exit conditions are restored
  within the 120-line budget.
- **Own checks.** 600-expression differential matrix, 100/ and 1000-operand
  chains, `goto`/`and`/`or`/table/call contexts, coroutine-yield metamethod
  chains, full suite, allocation gates, Unity package, and pre-commit.

## Follow-ups

- The remaining A6 target is the emulated `LuaState` and per-call `LuaLBuffer`
  scaffolding in `string.find`/`gsub`; it is tracked in
  [#398](https://github.com/Ambiguous-Interactive/NovaSharp/issues/398).
  `string.format` is at 3.1x native on this host and `..` chains are now at 2.0x.
- A chain that reaches `__concat` still executes the metamethod pair
  pairwise; that is required for metamethod order and yield behavior. Scalar
  suffixes of the same chain still fuse.
- If number-heavy chains become the next bottleneck, write each number straight
  into the fused builder instead of calling `CastToString` for a temporary
  string. The growing result string dominates the current benchmark, so this
  was not worth a separate change.
