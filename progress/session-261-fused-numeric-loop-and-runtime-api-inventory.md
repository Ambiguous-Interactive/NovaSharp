# Session 261 — Fused numeric-for back edge, scope-instruction elision, abort-safe entry, runtime API inventory

Issues: [#314](https://github.com/Ambiguous-Interactive/NovaSharp/issues/314),
[#318](https://github.com/Ambiguous-Interactive/NovaSharp/issues/318),
[#319](https://github.com/Ambiguous-Interactive/NovaSharp/issues/319),
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Inventory and baseline

`gh api 'repos/Ambiguous-Interactive/NovaSharp/issues?state=open&per_page=100&page=N'`
returned 79 issues on page 1 and none on page 2, so pagination is exhausted.
There were no open pull requests (session 260's #316 had merged), and `main` at
`2ba22ec9` was green for Tests, Benchmarks, CSharpier, and Pages. The session
objective ranks API surface, Unity compatibility, and performance ahead of
Lua-spec work. The maintainer also noted that the host debugger is legacy code
that may be redesigned freely, so VM hot paths no longer carry debugger-only
branches for the new instructions.

## Slice

- **Fused numeric-for back edge (#314).** `Incr` + `JFor` became one `ForLoop`
  instruction, the counterpart of reference Lua's `OP_FORLOOP`. When the loop
  scope has no to-be-closed variables, `ForLoop` also does the work of the
  `Leave`/`Enter`/`StoreLcl` sequence between iterations: it clears the scope's
  slots (so body locals and captured upvalue cells stay fresh per iteration and
  `ValueSlot.IsActive` keeps its meaning), stores the new index into the control
  variable, and resumes at the body. The `Enter`/`StoreLcl` pair runs only on the
  first iteration, and the `Leave` after `ForLoop` runs once on exit. A scope with
  to-be-closed variables keeps an explicit per-iteration `Leave` before `ForLoop`.
  A finished loop no longer computes the final increment (the exit pops the
  controls), as in reference Lua. The chunk dump version is now `0x152`; `Incr`'s
  opcode value is retired.
- **Scope-instruction elision.** `Enter`, `Leave`, `Exit`, and `Clean` are no
  longer emitted for blocks whose clear range is empty (they can hold no
  to-be-closed variables), so `if`/`while`/`repeat`/`do` blocks without locals
  dispatch nothing to enter or leave.
- **Two label bugs found and fixed while changing `Clean`.** A label's `Clean`
  started at `To + 1`. For a block without locals of its own (`To = -1`) that
  cleared from slot 0, wiping enclosing locals: `local x = 10 do ::top:: do local
  y = 1 end print(x) end` failed with "attempt to index a nil value" where Lua
  5.2–5.5 print `10`. It also never cleared locals declared after the label, so a
  backward `goto` reused captured variables (`2 2 2` instead of reference Lua's
  `0 1 2`). `Clean` now clears from the first local declared after the label
  through nested blocks, split around to-be-closed slots: `Enter` registers those
  for the whole block and redeclaring one closes its previous value, so clearing
  them would drop the registration. Ordinary locals beside a closer are fresh too
  (the independent review found that case, which a first cut still got wrong).
- **Multi-value numeric-for controls (found by an edge-case sweep and confirmed by
  review).** In Lua 5.3+ an integer loop whose start or step was a multi-value
  call, such as `for i = s:find("b"), #s do`, left the raw tuple in its control
  slot. On `main` the start case threw `InternalErrorException: Can't assign
  number to type Tuple` and the step case iterated `1,1.0,1.0`. `ForPrep` now
  stores the adjusted scalars, as its float path already did.
- **Abort-safe processor entry (#318).** `EnterProcessor(ref bool entered)`
  claims thread ownership, the call-frame cache, the entry counters, and the
  parent coroutine-stack push in one `finally` and sets `entered` there, like
  `Monitor.Enter(object, ref bool)`. All four callers call it inside their `try`
  and gate cleanup on `entered`, so a Unity Mono `Thread.Abort` can no longer
  strand ownership or the cache claim between entry and the guarded `finally`.
  The thread-mismatch error still throws with nothing claimed; `ResumeCoroutine`'s
  catch-all now requires `entered`, so a rejected cross-thread resume no longer
  risks marking the running coroutine dead (`RejectedCrossThreadResumeLeavesRunningCoroutineIntact`
  fails with "found Dead" without the guard).
- **Runtime API inventory (#319).** The interpreter already tracked its surface
  with `PublicApiAnalyzers`, but `WallstopStudios.NovaSharp.Interpreter.Infrastructure`
  ships in the Unity runtime without an inventory. It now has
  `PublicAPI.Shipped.txt`/`PublicAPI.Unshipped.txt`, and
  `test_every_runtime_assembly_tracks_its_public_api` fails for any `src/runtime`
  project without them. Generating the inventory exposed nine implementation
  types (dump reader/writer, `UndisposableStream`, `Xoshiro256StarStar`, the Lua
  5.1 and 5.4 random providers, and the `System*` default providers) that no
  public signature or non-test project uses; they are now internal, shrinking the
  assembly's public surface from 152 to 46 entries. The host-facing interfaces and
  deterministic providers stay public.

## Measurements

Interleaved CPU-probe runs of `main` (`2ba22ec9`) and the branch, with
`DOTNET_TieredCompilation=0`, pinned to two cores (`taskset -c 2,3`), best of
3 rounds × 3 processes per side. The host's load average was 4–8, so only
best-of times are compared. Scenarios that moved by less than ±1% in one run
were rerun as a focused batch (best of 3 × 4).

| Scenario | `main` | branch | Change |
| --- | ---: | ---: | ---: |
| Empty numeric loop, 31k iterations | 972 µs | 523 µs | −46.2% |
| TableIntFillIter | 628 µs | 496 µs | −21.0% |
| TableMutation | 46.2 µs | 40.0 µs | −13.4% |
| BinaryTrees | 18.98 ms | 17.63 ms | −7.1% |
| CoroutinePingPong | 213 µs | 198 µs | −6.9% |
| NumericLoops | 989 µs | 954 µs | −3.6% |
| EightQueens (focused) | 929 µs | 897 µs | −3.5% |
| SpectralNorm (focused) | 15.65 ms | 15.26 ms | −2.5% |
| TowerOfHanoi (focused) | 5.56 ms | 5.43 ms | −2.4% |
| FibonacciRecursive (focused) | 346.5 ms | 342.0 ms | −1.3% |
| NBody | 1.835 ms | 1.817 ms | −1.0% |
| TableNextTraversal | 345 µs | 345 µs | 0.0% |

Generic-`for` loops (`pairs`, `ipairs`, `next`, closure iterators) are
unchanged (within ±2.4% noise): this slice does not touch their dispatch (#320).

## Verification

- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full`: 16,965 passed, 0 failed.
- New C# tests with paired fixtures: `BackEdgeGivesEveryIterationFreshLocals`,
  `ToBeClosedBodyClosesOnEveryIteration`, `MultiValueControlsAdjustToFirstValue`,
  `LabelInBlockWithoutLocalsKeepsEnclosingLocals`, `BackwardGotoCreatesFreshLocals`,
  `BackwardGotoClosesToBeClosedLocals`, `NumericLoopChargesOneInstructionPerIteration`,
  `RejectedCrossThreadResumeLeavesRunningCoroutineIntact`, and data-driven emitter
  tests for `EmitClean` and the scope-instruction elision. Every new fixture was
  run under the matching reference interpreters before being committed.
- Enforced reference comparison (`run-lua-fixtures-fast.sh` +
  `compare-lua-outputs.py --enforce`) on the final build: 5.1, 5.2, 5.3, and 5.5
  report no unexpected mismatches. 5.4 reports only the two fixtures that the
  devcontainer's Lua 5.4.4 fails and CI's 5.4.7 passes (#315).
- `python3 scripts/quality/test_build_gates.py` (the new runtime-inventory test
  fails on `main`), `python3 tools/test_lua_fixture_metadata.py`, CSharpier,
  Markdown format and link checks, PLAN hygiene, and the skill index check pass.
- Two independent adversarial reviews of the VM diff. The first found the
  multi-value control regression (the old `Incr` threw on a tuple; the fused
  instruction would have read it as zero) and the closer-adjacent `goto` case;
  both are fixed and pinned above. The second found no regressions, confirmed the
  fixes against a `main` build, and found the older mismatches filed as #322–#324.

## Remaining

- #320: fuse the generic-`for` iteration the same way.
- #321: drive the debugger from a compiler line table. Stepping no longer stops
  on `do`/`end` lines that have no other instruction.
- #322: a backward `goto` must close to-be-closed locals declared after its
  label, in reverse order, at the jump. This predates the session; the second
  review found it.
- #323: `goto continue` past a local to an end-of-block label fails to
  compile (5.2+). This predates the session; the second review found it.
- #324: Lua 5.3 integer zero step on a descending range, and the line reported
  for a `__close` error at the end of an iteration.
- #315: the devcontainer's Lua 5.4.4 still reports the two known comparison
  mismatches that CI's 5.4.7 does not.
