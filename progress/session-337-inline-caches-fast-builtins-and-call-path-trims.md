# Session 337 — inline caches, fast math builtins, and call-path trims

Advances the Phase A5/A4.5 call-path and arithmetic work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) while
preserving exact Lua 5.1–5.5 behavior and the netstandard2.1/Unity package
dependency constraints.

## Change

- **Flat literal operand storage.** `InstructionStore` compacted literal
  operands into a contiguous `InstructionValue[]` alongside the existing flat
  instruction array, with the same bounded post-execution slack and segmented
  page fallback. Literal-operand handlers now fetch from one array instead of a
  paged directory on every fused arithmetic/comparison instruction. Literal
  compaction allocates exact capacity on first execution and bounded slack on
  post-execution recompaction; memory estimation includes the retained value
  arrays.
- **Comparison-folding fetch trims.** Fused comparison result storage reads the
  flat executable array directly with one bounds check per index and falls back
  to a non-inlined paged resolver only for segmented stores. Literal arithmetic
  and comparison slow paths moved out of the hot handlers so their frames no
  longer retain fallback literal temporaries. The plain dispatch loop now keeps
  `currentFrame` valid at loop entry and after returns instead of checking and
  refreshing it per Local/Args/Ret/ForLoop/Store/UpValue operation; `UpValue`
  and `Local` handlers receive the cached frame directly.
- **Cached varargs symbol flag.** `SymbolRef` records whether its name is the
  Lua varargs marker on creation, binary deserialization, and name updates, so
  `ExecArgs` single/two-parameter fast paths test a flag instead of comparing
  the symbol string on every call.
- **Table-field inline caches.** `TableStorage` maintains a 64-bit mutation
  version bumped on every write/removal/clear/compaction route. Each `Processor`
  owns a lazy 64-entry direct-mapped `NamedIndexCache` (so sibling coroutine
  processors never share cache storage) keyed by instruction index, literal
  value index, weak table identity, and table version for successful non-nil
  named field reads. Scalar values are stored inline; reference payloads are
  retained through weak references so the cache never extends Lua object
  lifetimes or requires callback-boundary clearing. The entry array and weak
  holders allocate only on a cold cache miss (explicit slow-path allowance);
  steady-state cache hits are allocation-free. Processor memory statistics
  include retained cache bytes. The cache lookup/store methods stay out of line
  to keep JIT compilation cost within the native instruction budget.
- **Contextless argument-view span fast path.** `CallbackFunction` and the VM
  invoke contextless argument-view callbacks directly over the value stack span
  when contiguous, avoiding generic stack validation and argument-view
  conversion; ownership checks and method-call normalization remain intact.
- **Fast math builtins.** Module registration attaches an internal
  `FastBuiltinKind` to pure contextless math callbacks (`math.sin`,
  `math.cos`) without adding reflection work. In plain/non-debugger calls with
  one numeric argument, the VM computes the result without renting a CLR call
  frame or constructing an argument view. Non-number arguments, other arities,
  debugger-attached calls, foreign-script callbacks, and overridden module
  entries fall back to the normal callback path so coercion, errors, and stack
  behavior remain exact. `CallbackArgumentsView` gained numeric/optional-numeric
  fast readers used by the remaining math helpers.

## Measurements

Deterministic callgrind hot-method self-instructions on saved baseline
(`baeda887`) and current probe builds (`scratch/CpuProbe`, Lua 5.4; output
digests equal):

| Scenario | Baseline hot-method Ir | Candidate hot-method Ir | Delta |
| --- | ---: | ---: | ---: |
| `FibonacciRecursive` (`fib(22)`, 4 runs) | 233,248,424 | 227,747,744 | **−2.358%** |
| `NumericLoops` (4 runs) | 23,615,378 | 16,354,682 | **−30.746%** |

Pinned wall-clock comparison against the same-run NLua oracle
(`DOTNET_TieredCompilation=1`, 2 CPUs, `Process.TotalProcessorTime`, best of
five 0.5s rounds):

| Scenario | First probe (load ~16) | High-load probe (load ~35) | Ratio range |
| --- | --- | --- | ---: |
| `FibonacciRecursive` | 143,995.3 us vs 65,158.8 us | 206,581.5 us vs 73,789.6 us | **2.21x–2.80x** |
| `NumericLoops` | 221.1 us vs 237.9 us | 319.5 us vs 328.7 us | **0.93x–0.97x** |

Both probes kept `FibonacciRecursive` inside the PLAN 2–3x NLua gate and
`NumericLoops` faster than NLua.

`NumericLoops` replaced the `InternalExecCallClrFast` frame/view path
(2,799,968 baseline self instructions gone; the fast builtin helper runs at
1,192,000 self instructions for 16,000 calls, with
`CallbackArgumentsView.TryRawGet`, `LuaValue.CheckType`, and `MathModule.Sin`/
`Cos` gone from the hot list) and cut the named-index path from baseline
`ExecIndexBasicNamed`/`ExecIndexNamed` plus `FindStringHashed` (4.68M combined)
to 3.63M with the weak inline cache.

## Validation

- `./scripts/build/quick.sh` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,463 passed, 0 failed, 0 skipped.
- Focused: `MathModule` (694), `CompilerDispatchFolding` (233),
  `ByteCodeTUnitTests` (134), `NamedIndexCacheTUnitTests` (3),
  `SymbolRefTUnitTests` (6), `TableStorageTUnitTests` (81),
  `DeferredValueStackClearTUnitTests` (28) — passed.
- New and extended fixtures print `ok` under reference `lua5.1`–`lua5.5`.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — corpus
  regenerated (2,079 snippets; manifest unchanged).
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean (9 allowlisted
  patterns).
- `python3 scripts/lint/check-suppressions.py` — clean (199 suppressions).
- `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `bash scripts/packaging/build-unity-package.sh` — passed, four-DLL runtime
  payload unchanged.
- Deterministic instruction-count gate
  (`artifacts/instruction-deltas-s337.md`, baseline `baeda887`, four baseline
  runs plus one candidate profile per scenario, output digests equal):

| Scenario | Baseline median | Candidate median | Delta | Native delta | Gate |
| --- | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,687,525 | 6,608,868 | −1.176% | +0.840% | **IMPROVEMENT** |
| `OneResultCall` | 9,396,785 | 9,244,125 | −1.625% | +0.165% | **IMPROVEMENT** |
| `CoroutineResume` | 8,367,466 | 8,227,323 | −1.675% | +1.009% | **IMPROVEMENT** |
| `TableGetSet` | 20,136,435 | 19,943,985 | −0.956% | +0.182% | **IMPROVEMENT** |

All four scenarios passed the instruction-count, total-delta, and native gates.
`bash scripts/dev/pre-commit.sh` passed.

## Review hardening

- Reworked the inline cache to retain both table identity and reference values
  weakly (eliminating strong retention/GC-lifetime hazards and the previous
  boundary-clearing requirement), made the mutation version 64-bit, and kept
  the cache lookup/store methods out of line to stay inside the JIT compile
  native-instruction gate.
- Addressed review findings by moving the cache from the script-shared
  `InstructionStore` into a per-`Processor` `NamedIndexCache` (removing
  concurrent sibling-coroutine races), replacing null-conditional expressions
  with explicit null checks, and documenting the cold-miss cache allocation as
  an explicit slow-path allowance while warm hits stay allocation-free.
- Restored comparison-folding flat bounds checks to the emitted instruction
  count instead of retained array capacity.
- Replaced attribute-reflection fast-builtin discovery with a direct
  `ModuleRegister` lookup to remove startup reflection overhead from the native
  gate, and added a table-valued weak-cache retention regression test plus
  additional mutation-route, fixture, and regressions coverage.

## Residual

- Unity Mono/IL2CPP runtime measurements remain blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
- Remaining A5/A4.5 levers: safe global-import caching, and further
  call-frame/dispatch trimming for Fibonacci if a later scoreboard pass wants
  closer than 2.2x NLua.
