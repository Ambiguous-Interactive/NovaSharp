# Session 280 — call-frame reset hot path

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the bounded frame study in
[#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307). The slice
removes the two remaining clear costs on the per-call return path — a pair of
write-barrier helpers and the `Array.Clear` intrinsic call — without changing
frame layout or the reset contract.

## Backlog and CI review

- Open issues: 124 across two cursor pages (100 + 24, page 3 empty,
  `hasNextPage: false`). No open pull requests. `main` CI was green on
  `3fa2e620` (CSharpier, Tests, Benchmarks, Pages).
- Highest gameplay-impact open issues remain the host-process crashes and
  semantic divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)),
  the CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  and the `io.open` mode matrix
  ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)).
- This session keeps the planned A5 slice: `PLAN.md` said to run the #307 frame
  study after A2 instruction storage, and the profile still measured the
  return/reset path. The parity bugs above remain queued.

## Profile and isolation

A fresh `dotnet-trace` sample profile of `fib(30)` still attributes almost all
time to the dispatch loop (`ProcessingLoopCore` 78.8%, `ExecArgs` 3.8%,
`ReturnCallFrame` 2.9%, `CallStackItem.Reset` 0.7%). The sampled shares
under-report reset work because the JIT inlines the scope clear into
`ReturnCallFrame`. The JIT disassembly exposed the real costs:

- `CallStackItem.Reset` was a 576-byte non-inlined method whose two
  `LuaValue.Nil` assignments compiled to `CORINFO_HELP_ASSIGN_BYREF`
  write-barrier helpers (`Function` and `ErrorHandlerBeforeUnwind`).
- The retained-scope path called `Array.Clear` for almost every return, even
  though retained scopes have at most 16 slots and the common functions in the
  fib/Hanoi workloads use one to four locals.
- `ReturnCallFrame` was not inlined at the ordinary return sites.

Isolation probes: stubbing the whole `Reset` body measured the ceiling;
removing only the scope clear did not reproduce the gain; replacing the two
`Nil` stores with `default` removed both helpers, and the short zero-store loop
recovered the remaining small-scope clear cost. Forcing inlining of
`ReturnCallFrame` (but not `RentCallFrame`) helped call-heavy Hanoi and left fib
neutral; inlining `RentCallFrame` measured neutral/mixed and was dropped. The
final tier-0 disassembly has zero `ReturnCallFrame` call sites and zero
`ASSIGN_BYREF` helpers in `Reset`.

## Change

- `LuaValue.Nil` is exactly `default` (the facade already tests
  `default(LuaValue) == LuaValue.Nil`). Resetting the two value fields with
  `default` lets the JIT emit plain zero stores instead of byref copies with
  write barriers.
- `CallStackItem.Reset` clears the used retained-scope prefix with a short
  zero-store loop. Oversized scopes still return to the shared pool with
  `clearArray: true`, so no slot retains a Lua reference.
- `ReturnCallFrame` is marked `AggressiveInlining` after the measured gain;
  `RentCallFrame` keeps its normal call.
- Added `RetainedScopeResetSurvivesRecursiveReuse`, a 14-slot retained-scope
  recursive fixture (parameter, twelve locals, accumulator) plus a tail call,
  and regenerated the corpus (2,224 snippets). Added C# tests for the maximum
  retained scope and for dropping a weakly referenced table from a reused
  frame; removing the clear loop makes the retention test fail.
- No Lua-visible behavior, host API, debugger contract, bytecode format, or
  allocation budget changed. The reset contract, captured-local isolation, and
  zero scope rentals are covered by the existing tests plus the new fixture and
  reset test.

## Measurements

`scratch/CpuProbe` (facade `LuaEngine.Compile`/`LuaChunk.Run`,
`Process.TotalProcessorTime`), pinned to two cores, 1.5 s warm-up, best of five
0.5 s rounds, six alternating base/final pairs per mode. Base is `main` at
`3fa2e620`; final is this branch.

Deterministic fully optimized mode (`DOTNET_TieredCompilation=0`):

| Pair | fib base µs | fib final µs | Δ | Hanoi base µs | Hanoi final µs | Δ |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 297,856 | 287,474 | −3.5% | 4,672.8 | 4,416.5 | −5.5% |
| 2 | 294,527 | 289,405 | −1.7% | 4,740.6 | 4,479.1 | −5.5% |
| 3 | 310,549 | 283,493 | −8.7% | 4,637.2 | 4,484.8 | −3.3% |
| 4 | 293,364 | 283,878 | −3.2% | 4,568.5 | 4,414.7 | −3.4% |
| 5 | 295,632 | 283,693 | −4.0% | 4,665.8 | 4,471.0 | −4.2% |
| 6 | 302,592 | 288,412 | −4.7% | 4,648.2 | 4,479.8 | −3.6% |
| Median | **296,744** | **285,676** | **−3.7%** | **4,657.0** | **4,475.1** | **−3.9%** |

Tiered production mode (four pinned cores, six 0.5 s rounds; the host became
bursty after the first pair, so these are report-only):

| Pair | fib base µs | fib final µs | Δ | Hanoi base µs | Hanoi final µs | Δ |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 388,594 | 341,894 | −12.0% | 6,231.5 | 5,603.9 | −10.1% |
| 2 | 322,293 | 309,495 | −4.0% | 5,125.8 | 4,780.7 | −6.7% |
| 3 | 311,705 | 305,429 | −2.0% | 5,015.1 | 4,814.5 | −4.0% |

A broad `CpuProbe all` pass plus three alternating five-round pairs for the
scenarios that moved found no consistent regression: `NumericLoops`,
`CoroutinePingPong`, `TableStringKeyLookup`, `BinaryTrees`, and `StringMixed`
were neutral or faster, while `TableIntFillIter` and `NBody` stayed within run
noise.

Same-run NLua comparison on the final build: `fib(30)` 5.31x NLua and Hanoi
6.03x NLua (previous PLAN figure was 7.1–7.3x / 7.6–7.8x before the recent call
path sessions).

## Verification

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh` — 17,080 passed, 0 failed, 0 skipped.
- `./scripts/test/quick.sh --full -c CallStackItemPoolReuse` — 37/37 passed,
  including the new max-retained-scope reset test, the weak-reference retention
  test, and the recursive retained-scope fixture across Lua 5.1–5.5. The
  retention test was confirmed red with the clear loop removed and green with
  it restored.
- `./scripts/test/quick.sh --full -c AllocationBaseline` — 8/8 passed,
  including the 0 B one-result call, retained-script, and zero scope-rental
  gates.
- `dotnet tool run csharpier check` on the changed files — clean.
- Lua comparison corpus 5.1–5.5: 5.1 1,114/236, 5.2 911/178, 5.3 1,101/292,
  5.5 1,281/314 (pass/both-error, zero mismatches); 5.4 reproduces only the two
  known devcontainer reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`). The new
  `RetainedScopeResetSurvivesRecursiveReuse` fixture is included in the
  regenerated 2,224-snippet corpus and runs on 5.1–5.5.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 package
  builds.

## Residual

- The A5 exit gate remains open: fib is 5.31x NLua and Hanoi 6.03x, still above
  the 2–3x target. The remaining return path is the rent/cache bookkeeping and
  the interpreter dispatch, not the reset stores.
- [#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307) keeps
  the depth-owned frame-array experiment open. Its remaining ceiling is the
  rent/return publication and cache bookkeeping, now roughly 2–3% of fib, and
  it must retain the existing exact-once close/coroutine/debugger contracts.
- [#404](https://github.com/Ambiguous-Interactive/NovaSharp/issues/404) and the
  parser cluster in [#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401)
  remain the cold-load follow-ups.
- NovaSharp's `__mode` weak tables never drop collected keys or values
  ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)); the
  fixture therefore proves retention release with an exact C# `WeakReference`
  test instead of a Lua weak-table assertion.
