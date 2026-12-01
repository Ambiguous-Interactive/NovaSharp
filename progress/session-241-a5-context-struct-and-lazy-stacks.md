# Session 241 — allocation-free script contexts and lazy coroutine stacks

Issue: [#240](https://github.com/Ambiguous-Interactive/NovaSharp/issues/240) (Phase A5
follow-up to [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)).

## Slice

Two measured A5 allocation costs, closed together because they share the coroutine
create/resume scoreboard:

1. `ScriptExecutionContext` was a class allocated once per contextful CLR callback. It is
   now a value type: the VM hands each callback a stack copy instead of a heap object.
   Each context carries a globally unique identity that every copy shares. Direct
   invocations register that identity in a shared depth map, so every copy of the
   dispatch context (including a retained copy on another thread, and dynamic contexts
   with no callback) observes the direct invocation while a reentrant VM dispatch gets a
   fresh identity and stays distinct. Enters and exits are serialized so a concurrent
   enter cannot be lost by a release.
2. `FastStack` no longer allocates a backing array when asked for zero starting capacity,
   and both VM stacks start empty. Coroutines and `new Script()` grow their stacks
   geometrically on first use instead of reserving 512 value slots (about 16 KiB) up
   front.

No Lua-visible behavior changed. The only host-visible API change is that
`ScriptExecutionContext` is a struct: unbound contexts are `default` instead of `null`,
and validation now throws `ArgumentException` rather than `ArgumentNullException`.

## Issue inventory

`gh issue list --state open --limit 100` returned 69 open issues (PRs excluded), and the
list is shorter than the limit, so pagination is exhausted. `gh pr list --state open`
returned `[]`.

Gameplay-impact ranking: Lua-visible semantic parity first, then Phase A5 allocation
gates (#240, #108), then quality-platform follow-ups (#271, #259, #261). #240 was the
highest-impact measurable performance slice and is the one this session completes.

## Main CI baseline

`gh run list --branch main` showed the latest `main` commit `d6f07ae2` green for Tests,
CSharpier, Benchmarks, Pages, and Dependabot. No main-branch RCA was needed.

## Measurement method

`GC.GetAllocatedBytesForCurrentThread` over warmed loops, same machine, same .NET runtime.
Baseline is worktree `d6f07ae2` (the `main` parent of this branch); `after` is this
branch. Timings are indicative because the host is shared; allocation counts are exact.

| Path | Before | After |
| --- | ---: | ---: |
| `new Script(Complete)` | 331,226 B / 280.3 us | 314,282–317,250 B |
| `new Script(Complete)` retained | 259,231 B | 242,287–245,255 B |
| Coroutine create | 17,384 B / 5.56 us | 592 B / 1.13 us |
| Suspended resume, 1 argument | 48 B / 1.648 us | **0 B** / 1.598 us |
| Suspended resume, 3 arguments | 168 B / 1.215 us | 120 B / 1.177 us |
| Lua `coroutine.resume` loop | 265.46 B / 2.463 us | 209.18 B / 2.338 us |
| Coroutine ping-pong (per step) | 145.47 B / 2.696 us | 89.22 B / 2.459 us |
| Benchmark `CoroutinePingPong` (256 steps) | 209.67 B / 1.582 us | 99.30 B / 1.427 us |
| CLR callback loop | 1.111 us/call | 1.116 us/call |

Coroutine creation drops 96.6%, `new Script()` retained memory drops exactly 16,944 B
(the two preallocated stacks; the absolute total varies with lazily populated per-script
caches), the benchmark ping-pong workload drops 52.6% per step, and the single-value
resume path reaches the exact-zero allocation the A5 exit criteria require. The residual 120 B on
the three-argument resume and 89–99 B per ping-pong step predate this change and come
from escaped argument/tuple materialization, not the context.

## Implementation

- `Execution/ScriptExecutionContext.cs`: class → struct. `CallingLocation` and
  `IsDynamicExecution` are readonly fields; `HasProcessor` replaces null checks.
  Direct invocations register the context identity in a shared depth map, so retained
  copies (including worker threads) observe the scope and reentrant VM dispatches stay
  distinct. Mutations are serialized; readers use the concurrent map without a lock.
  Identities come from a process-wide counter so they cannot collide across threads,
  and the VM dispatch path stays allocation-free.
- `DataStructs/FastStack.cs`: a zero starting capacity uses `Array.Empty<T>()`, so no
  backing array is allocated until the first push.
- `Execution/VM/VmStackDefaults.cs`: both stacks start at zero and grow on demand.
- `IScriptPrivateResource.cs`: the resource/context ownership check is factored into a
  script-level helper, and a context overload keeps `Coroutine.Resume` from boxing the
  context inside the ownership guard.
- `HotPathAllocationAnalyzer`: `NS1001` reports `ScriptExecutionContext`
  construction when it allocates: a class context, any boxing conversion of a
  value-type context (`ScriptExecutionContext` or a `Nullable<ScriptExecutionContext>`)
  to `object`/an interface, or an `object`-declared method call such as `GetType()` that
  boxes the receiver. Unboxed value-type construction stays clean.
- `scripts/lint/check-vm-hotpath-allocations.py`: dropped the obsolete textual
  `new ScriptExecutionContext` rule; the compiled analyzer remains the complete guard.
- Six obsolete `#pragma warning disable NS1001` context suppressions removed.
- Public API: `ScriptExecutionContext` parameterless constructor and the
  `DynamicExpression.Evaluate` default-value signature updated in
  `PublicAPI.Unshipped.txt`; the stale shipped signature was removed.

## Regression coverage

- `CoroutineCreationDoesNotPreallocateValueStorage` fails on the old stacks (17 KB/op)
  and passes below 2 KiB/op.
- `SuspendedResumeReusesProcessorYieldRequest` still gates the warmed resume at 96 B; the
  measured value is now 0 B.
- `FixedDynValueCallToCallbackViewAvoidsContextAllocation` now asserts both contextful
  and contextless callback-view calls allocate 0 bytes; it fails on the old class
  context (nonzero for contextful).
- `ScriptExecutionContextTUnitTests.RetainedContextObservesDirectInvocationFromSiblingCopy`
  proves a callback that retained its context sees a direct invocation started through
  another copy; `VmDispatchDuringDirectInvocationIsNotMarkedDirect` proves a reentrant
  VM dispatch gets a fresh identity; `RetainedDynamicContextObservesDirectInvocation`
  covers contexts without a callback; `WorkerThreadObservesRetainedDirectInvocation`
  covers a worker thread reading a retained copy; and
  `NestedDirectInvocationsKeepContextActive` covers the nested depth accounting.
- `HotPathAllocationAnalyzerTUnitTests.IgnoresValueTypeScriptExecutionContextInHotPath`
  is the unboxed negative control;
  `ReportsBoxedValueTypeScriptExecutionContextInHotPath` covers boxing a fresh value,
  `ReportsBoxedExistingScriptExecutionContextValueInHotPath` and
  `ReportsBoxedNullableScriptExecutionContextValueInHotPath` cover existing and nullable
  values, `ReportsObjectMethodInvocationOnScriptExecutionContextInHotPath` covers boxed
  receiver calls, and `ReportsHeapAllocatedScriptExecutionContextInHotPath` keeps the
  class-stub control.
- `CoroutineCreationAndResumeDispatchPreservesValues` adds the required Lua fixture
  (`CoroutineCreationAndResumeDispatchPreservesValues.lua`): two coroutines, four yields,
  a `pcall(tostring, ...)` override inside a coroutine, and the final resume. The Lua
  script asserts the four string yields and the inner `true, true, 'ctx', true, 'done'`
  results, and the C# test asserts the same values from the returned tuple. Output is
  identical on reference Lua 5.1–5.5.
- Capacity tests now assert lazy growth (`Capacity` starts at 0, grows past the workload
  depth) instead of a 512-slot seed.
- Unbound-context tests use `default` and the `ArgumentException` contract.

## Verification

- `./scripts/build/quick.sh --all` — clean build, 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,557 passed, 0 failed.
- Focused: `Coroutine` 872/872, `ProcessorCoreLifecycle` 44/44, `ScriptCall` 595/595,
  `BasicModule` 305/305, `ModuleArgumentValidation` 16/16,
  `HotPathAllocationAnalyzer` 25/25.
- Lua fixture corpus against reference Lua 5.1–5.5 (`run-lua-fixtures-fast.sh` +
  `compare-lua-outputs.py`), full corpus: 5.1 1046 match / 237 both-error / 0 mismatch;
  5.2 836 / 179 / 0; 5.3 1020 / 293 / 0; 5.4 1140 / 302 / 2; 5.5 1193 / 314 / 0. The two
  5.4 mismatches are the pre-existing
  `OperationsUseVersionedIndexingAndLength` and
  `GenericForClosingValueFollowsLexicalExitOrder` cases recorded in sessions 230 and 240.
- `bash scripts/packaging/build-unity-package.sh` — the netstandard2.1 Unity package
  builds with the value-type context.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean, self-tests included.
- `python3 tools/test_lua_fixture_metadata.py` — 6/6 passed after regenerating the corpus.
- `dotnet tool run csharpier check .` — clean.

## Follow-ups

- [#240](https://github.com/Ambiguous-Interactive/NovaSharp/issues/240) is complete for
  the context allocation and the initial stack reservation. The remaining A5 work stays
  in [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108): CoreLib
  argument-view registration, the return-buffer writer, `new Script()` below 100 KiB,
  and the residual multi-value resume allocations.
- The value-type context makes the A5 span-based callback API less urgent for callback
  allocation, but the escaped argument lists called out in the analyzer suppressions are
  still real.
