# Session 242 — allocation-free coroutine tuple handoffs

Issue: [#279](https://github.com/Ambiguous-Interactive/NovaSharp/issues/279) (Phase A5
follow-up to [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) and
[#240](https://github.com/Ambiguous-Interactive/NovaSharp/issues/240)).

## Issue inventory and main baseline

`gh issue list --state open --limit 100 --json number` returned 69 open issues, so
pagination is exhausted (the result is shorter than the limit). `gh pr list --state open`
returned `[]`. The latest `main` commit `106fb7af` was green for Tests, CSharpier,
Benchmarks, and Pages.

Gameplay-impact ranking kept Lua-visible semantics first, then the A5 allocation gates
(#279/#108), then the quality-platform follow-ups (#271/#259/#261). #279 was the
highest-impact measurable performance slice: every Lua coroutine handoff allocated a
fresh `LuaValue[]` for its tuple.

## Slice

Remove the three per-step tuple arrays on coroutine handoffs by borrowing
processor-owned buffers:

1. Resume arguments pushed by `Processor.ResumeCoroutine` for 2–8 values.
2. Yielded values returned by a processor-owned `YieldRequest` for 2–4 values.
3. The `coroutine.resume` status/result tuple built by `CoroutineModule.Resume`.

Genuinely escaped tuples are still copied: `ExecRet`, continuation invocation, public
`Processor.Call`/`CallChunk` results, direct `Coroutine.Resume`, `coroutine.wrap`, and
public callback invocation. No Lua-visible behavior or public method signature changed.

## Liveness rule

Lua has no first-class multiple values. A tuple is visible to the VM only while a value
stack slot references it, so a buffer is reusable when no slot references its array.
`Processor.BorrowTuple` scans the value stack and reuses a same-arity buffer only when it
is unreferenced; otherwise it grows the per-processor buffer list. The scan also covers
nested yields in argument lists (`sink(coroutine.yield(), coroutine.yield())`), where an
earlier resume tuple is still pending when a later resume executes.

Buffers are cleared when a coroutine processor is recycled, are counted in the
processor's approximate retained-stack statistics, and are only allocated on first use,
so coroutine creation does not pay for them.

## Measurements

Same machine, same .NET 8 runtime, best of 12–16 stopwatch rounds over 4,096 operations
after warmup and blocking collections. Baseline is a worktree at `106fb7af`; after is this
branch. `luaResume0` resumes a coroutine that yields one value; `luaResume3` passes three
values and yields three; `pingPong` is the producer/consumer loop from the benchmark;
`directResume3` calls `Coroutine.ResumeValues(1, 2, 3)` from C#.

| Path | Before | After |
| --- | ---: | ---: |
| `luaResume0` | 0.84–0.97 us / 88.34 B | 0.78–1.40 us / 0.34 B |
| `luaResume3` | 1.19–1.26 us / 392.69 B | 0.88–1.16 us / 120.77 B |
| `pingPong` | 0.94–0.95 us / 88.65 B | 0.76–0.88 us / 0.65 B |
| `directResume3` (multi-value yield) | 0.45–0.48 us / 240.01 B | 0.44–0.48 us / 120.01 B |

The remaining sub-1 B/op on zero-budget paths is runtime bookkeeping in the long
measurement window; the allocation gates measure a total of zero across their windows.
The three-value round trip retains one 120 B yield tuple because yielded values leave
the coroutine processor before the module consumes them; resume arguments and the status
tuple still borrow. `directResume3` retains one escaped result tuple per call because
the host receives a multi-value result; a single-value direct resume measures 0 B.

## Performance work

- `ProcessorTupleLeases.cs`: per-processor same-arity buffer list, value-stack liveness
  scan, escape copy, a 16-buffer cap for adversarial nesting, release of unreferenced
  values at suspension/death/recycle, and retained-byte accounting.
- `ProcessorCoroutines.cs`: resume-argument borrowing and death-time release of pinned
  values. Yielded tuples stay owned because they leave the coroutine processor before
  the module consumes them.
- `CoroutineModule.Resume` now accepts the execution context, builds the status tuple
  into the caller processor's buffer for VM dispatches, and flattens a trailing nested
  tuple with the same shapes as before. Failure tuples use the same path. The public
  legacy overload and dynamic host contexts always receive fresh tuples.
- Escape copies cover `ExecRet`, the CLR-callback continuation path, `Processor.Call`,
  `CallChunkCore`, `Script.Call` for direct CLR callbacks, public
  `CallbackFunction.Invoke`, and `ScriptExecutionContext.CompleteDirectClrCall`.
- `ProcessorMemoryStatistics` includes borrowed-buffer bytes.
- `scripts/lint/check-vm-hotpath-allocations.py` allowlists the deliberate buffer
  allocations with their liveness/escape justifications.

## Regression coverage

- `NestedResumeAndYieldTuplesPreserveValues` (all Lua versions) covers pending resume
  tuples across nested yields, a successful and failed `coroutine.resume` in the same
  argument list, repeated three-value round trips, keyed table storage, and a vararg
  pack of resume results.
- `PublicScriptCallResultsSurviveSubsequentResumes`,
  `FailureResumeResultsSurviveSubsequentResumes`,
  `PublicModuleResumeResultsSurviveSubsequentResumes`, and
  `ContextCallResultsSurviveSubsequentResumes` hold public `Script.Call`,
  `coroutine.resume` failure, public module, and `ScriptExecutionContext.Call`
  results across later resumes.
- `DirectResumeResultsSurviveSubsequentResumes` and
  `WrappedResumeResultsSurviveSubsequentResumes` prove returned multi-value tuples with
  distinct values keep their values after later resumes reuse the internal buffers.
- `ReturnedResumeTupleSurvivesCloseHandlerResume` (Lua 5.4+) runs a `coroutine.resume`
  from a close handler while the outer return tuple is live; the competing coroutine
  yields on every resume.
- `ClrCallbackCoroutineResumeResultsAreOwned` covers the public
  `Coroutine.Resume(context, ...)` CLR-callback boundary.
- `DirectResumeWithArgumentsAvoidsResumeTupleAllocation` gates direct `ResumeValues`
  with three arguments at 0 B and proves the coroutine observes the arguments.
- `MultiValueCoroutineRoundTripAvoidsResumeAndResultTupleAllocations` gates the Lua
  `coroutine.resume`/`yield` round trip below 160 B/op (measured 120 B because the
  yielded tuple is owned; resume arguments and the status tuple borrow).
- `ResumeFlattensResultsAndReportsSuccess` now re-reads the first result after the
  second resume in both coroutine-module suites.
- `AllocationBaselineTUnitTests` tightens coroutine create from 17,600 to 1,024 B/op,
  coroutine resume from 48 to 0, and adds `CoroutineResumeMultiValue` at 160.
- Three extracted fixtures (`NestedResumeAndYieldTuplesPreserveValues`,
  `ReturnedResumeTupleSurvivesCloseHandlerResume`,
  `WrappedResumeResultsSurviveSubsequentResumes`) join the corpus.

## Review hardening

An adversarial review reproduced a host-visible corruption through public
`Script.Call(coroutine.resume, ...)`: the dynamic execution context was bound to the
main processor, so `coroutine.resume` borrowed a result tuple that escaped to the host.
The fix treats dynamic execution contexts as host-facing (always fresh), makes the public
legacy `CoroutineModule.Resume` overload non-borrowing, copies in
`ScriptExecutionContext.CompleteDirectClrCall` before a direct CLR call result returns to
a host callback, and copies CLR-callback-coroutine results in `Coroutine.ResumeValues`.
Regression tests hold `Script.Call`, public-module, failure, `ScriptExecutionContext.Call`,
and CLR-callback-coroutine results across later resumes or main-processor unwinding.

A second review pass found that a failed self-resume could clear live buffers on a running
coroutine. Pre-entry resume failures now release only unreferenced buffers; death-time
clearing runs only after the coroutine actually started. The nested-yield fixture covers
self-resume while a prior resume result is pending.

The same review flagged value retention and adversarial buffer growth. Result buffers now
borrow only nil/boolean/number/void values, so strings, tables, userdata, functions, and
threads are never pinned by the cache. Yielded tuples stay owned: a yielded tuple leaves
the coroutine processor before the module consumes it, and copying it under that
cross-thread window would need another ownership protocol. Resume-argument buffers are
cleared when a coroutine suspends without a stack reference, dies, errors, closes, is
recycled, or when the main processor's outermost call unwinds with an empty value stack.
The borrow cache is capped at 16 buffers, and escaping tuples are copied with a bounded
node budget; budget exhaustion falls back to an iterative visited-map copy of the whole
tuple graph, so cyclic or heavily shared host tuples cannot recurse indefinitely or leave
borrowed arrays uncopied. Suspended yield tuples are copied before unreferenced resume
buffers are released, so a yield request cannot observe a cleared borrowed value.

## Verification

- `./scripts/build/quick.sh --all` — clean, 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,608 passed, 0 failed.
- Focused: `CoroutineModule` 436/436, `ProcessorCoroutineModule` 125/125,
  `AllocationBaseline` 7/7.
- Full Lua corpus against reference Lua 5.1–5.5 (2,606 fixtures):
  - 5.1: 1,048 match / 237 both-error / 0 mismatch
  - 5.2: 838 / 179 / 0
  - 5.3: 1,022 / 293 / 0
  - 5.4: 1,143 / 302 / 2 (pre-existing `OperationsUseVersionedIndexingAndLength`
    and `GenericForClosingValueFollowsLexicalExitOrder`)
  - 5.5: 1,196 / 314 / 0
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package builds.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean, 13 allowlisted.
- `python3 scripts/lint/check-suppressions.py` — clean.
- `python3 tools/test_lua_fixture_metadata.py` — 6/6 passed.
- `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `dotnet tool run csharpier check .` — clean.

## Follow-ups

- Phase A5 still needs the remaining CoreLib callback registrations, the hot call/return
  path work, and script-construction retained memory below 100 KiB; [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)
  and PLAN.md carry the measured gates.
- The tuple-buffer liveness rule assumes tuples are only retained outside the value stack
  at the guarded boundaries. A future debugger or host continuation path that evaluates
  Lua while holding a tuple local must copy it first; the invariant is documented on
  `ProcessorTupleLeases`.
