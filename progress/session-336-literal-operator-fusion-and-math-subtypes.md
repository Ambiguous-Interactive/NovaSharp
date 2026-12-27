# Session 336 — literal-operand superinstructions, fused comparison branches, and math result subtypes

Advances the Phase A5/A4.5 call-path and arithmetic work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) with
Unity-compatible bytecode and netstandard2.1 dependency constraints preserved,
and fixes math library return subtypes against reference Lua 5.1–5.5.

## Change

- **Numeric literal operator superinstructions.** `BinaryOperatorExpression`
  emits ten fused opcodes (`AddLiteral`, `SubLiteral`, `MulLiteral`,
  `DivLiteral`, `ModLiteral`, `FloorDivLiteral`, `PowerLiteral`, `EqLiteral`,
  `LessLiteral`, `LessEqLiteral`) when the right operand is a direct numeric
  literal and the left operand is not a literal. The left operand remains on
  the stack and the literal travels in `Instruction.Value`, removing the
  literal load/push/pop and its dispatch. Existing `InstructionFieldUsage`,
  `OpCodeStrings`, binary dump read/write/validation, and both dispatch loops
  are updated; the chunk format version is unchanged because old opcodes keep
  their layouts and old chunks load unchanged. Fallback for non-number left
  operands pushes the literal and runs the existing coercion/metamethod paths.
- **Fused comparison branch.** `StoreFusedComparisonResult` folds the
  compiler-emitted `ToBool`/`CNot` and, when budgets allow, the immediately
  following `Jf`, removing a comparison result write and a jump dispatch from
  hot conditions (`if n < 2`, `if i % 7 == 0`). Debugger, sandbox instruction
  budget, and auto-yield paths keep the coercion/jump instructions.
- **Inline arithmetic/comparison numeric fast paths.** Existing arithmetic
  opcodes now handle the float/mixed-number fast path directly with `NewFloat`
  instead of routing through `LuaNumber` wrapper helpers; integer fast paths
  keep their prior ordering. Comparisons evaluate integer, float, mixed, and
  float-only profiles directly and write their boolean into an existing stack
  slot instead of pop/push. `ForLoop` skips an empty scope-clear loop for
  loops with no body locals.
- **Math result subtype correctness and callback trimming.** `math.sin`,
  `cos`, `tan`, `asin`, `acos`, `atan`, `exp`, `log`, `sqrt` and the two-argument
  float helpers return `LuaValue.NewFloat`, preserving Lua 5.3+ float subtype
  instead of round-tripping through `FromDouble` integer normalization
  (`math.sin(0)` was incorrectly integer and paid `TryConvertToInteger`).
  `math.abs`, `math.fmod` (including integer fast path and `-1`/zero rules),
  `math.random`, and `math.randomseed` now return correct integer/float
  subtypes; integer random results no longer pass through `double`.
  `LuaValue.NewBoolean` returns the cached `True`/`False` values.

## Measurements

Deterministic callgrind method self-instructions on saved baseline/current
probe builds (`scratch/CpuProbe`, Lua 5.4; startup excluded from JIT-method
sums; output digests equal):

| Scenario | Baseline JIT self Ir | Candidate JIT self Ir | Delta |
| --- | ---: | ---: | ---: |
| `FibonacciRecursive` (`fib(22)`, 4 runs) | 272,395,842 | 233,422,713 | **−14.31%** |
| `NumericLoops` (4 runs) | 28,538,638 | 23,889,319 | **−16.29%** |

Paired pinned wall-clock probe (`DOTNET_TieredCompilation=0`, 2 CPUs,
`Process.TotalProcessorTime`, best of five rounds, 4 alternating pairs):

| Scenario | Paired median delta |
| --- | ---: |
| `FibonacciRecursive` | **−15.93%** |
| `NumericLoops` | **−13.56%** |

Existing deterministic instruction-count gate
(`artifacts/instruction-deltas-s336.md`, baseline `ae7b665b`, four baseline
runs plus one candidate profile per scenario, output digests equal):

| Scenario | Baseline median | Candidate median | Delta | Gate |
| --- | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,703,941 | 6,687,525 | −0.245% | **PASS** |
| `OneResultCall` | 9,551,377 | 9,395,481 | **−1.632%** | **IMPROVEMENT** |
| `CoroutineResume` | 8,368,421 | 8,368,270 | −0.002% | **PASS** |
| `TableGetSet` | 20,759,292 | 20,136,507 | **−3.000%** | **IMPROVEMENT** |

`FibonacciRecursive` moved from 184.7M to 144.4M dispatch-loop self
instructions and eliminated the separate `Literal`+`Sub`/`Less` dispatches;
`NumericLoops` moved from 9.64M to 7.87M dispatch-loop self instructions and
removed `ExecAddNumberSlow`/`ExecMulNumberSlow`/`TryConvertToInteger` from the
hot path.

## Validation

- `./scripts/build/quick.sh` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,423 passed, 0 failed, 0 skipped.
- Focused: `CompilerDispatchFolding` (218), `MathModule` (679), and new
  `NumericResultsPreserveSubtypes` × 5 — passed.
- Lua comparison corpus runner counts matched reference Lua for Lua 5.1
  (1,165/1,165 pass), 5.2 (964/964), 5.3 (1,155/1,155), 5.4 (1,287 NovaSharp
  vs 1,285 reference, the two known devcontainer reference artifacts), and 5.5
  (1,339/1,339); `compare-lua-outputs.py --enforce` passed for 5.1 and 5.2
  locally and the remaining lanes are covered by PR CI.
- New fixtures verified directly against `lua5.1`–`lua5.5`: both print `ok`.
- `bash scripts/packaging/build-unity-package.sh` — passed, four-DLL runtime
  payload unchanged.
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean (9 allowlisted
  patterns).
- `python3 scripts/lint/check-suppressions.py` — clean (199 suppressions).
- `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `python3 scripts/benchmarks/count-instructions.py` profile diffs recorded in
  `/tmp/opencode/profile-fib*` and `/tmp/opencode/profile-num*`.

## Review hardening

- Gated comparison-coercion and fused-`Jf` folding on the absence of an active
  sandbox instruction budget and coroutine auto-yield in `StoreComparisonResult`,
  `StoreFusedComparisonResult`, and `PushComparisonResult`, so instrumentation
  and instruction accounting still charge the compiler-emitted coercion/jump.
- `math.fmod` now checks the original, pre-coercion argument subtypes before
  choosing the integer remainder path, so numeric-string arguments keep
  reference Lua's floating-point remainder. The subtype fixture now asserts
  `math.fmod(4, "2")` returns a float and uses `type(value)` on Lua 5.1/5.2 so
  missing/nil results fail.

## Residual

- The literal superinstruction changes bytecode only for new compilations;
  precompiled chunks without literal-only patterns load unchanged.
- Remaining A5/A4.5 levers: table-field inline caches, fast builtins, and
  global-import caching; Unity Mono/IL2CPP re-entry stack measurements remain
  blocked on [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
