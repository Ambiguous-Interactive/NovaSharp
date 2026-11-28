# Session 230 — Processor-owned yield request reuse

Issue: [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) Phase A5
call-path allocation gates.

## Slice

`coroutine.yield` previously allocated a fresh `YieldRequest` object (about 160 B)
on every yield. The VM consumes that request synchronously before the coroutine can
run again, so one instance can safely live on the yielding `Processor` and be
repopulated per yield.

- `YieldRequest.Load` repopulates inline argument slots (0–4 values) and clears the
  previous materialized buffer. Larger yields still allocate their argument array.
- `Processor.CreateYieldRequest` lazily owns the reusable request and is used only
  when the VM dispatches the Lua module callback inside a yieldable coroutine. The
  public `CoroutineModule.Yield` wrapper always uses the independent allocation path.
- `CallbackFunction.Invoke` marks direct host callback invocations on the execution
  context, so a host callback that invokes the registered `coroutine.yield` callback
  directly receives independent requests and cannot overwrite one it still holds.
- `ResumeCoroutine` clears consumed values only when the request is the processor's
  own instance. Host-created requests keep their materialized arrays and inline
  arguments available for later inspection.
- Clearing a processed request also drops the cached inline arguments, so a
  completed coroutine does not keep the last yielded object alive.
- No public signature changed; `YieldRequest` remains the same type with internal
  population helpers.

## Evidence

Allocation probe: one coroutine suspended in `while true do a,b,c = coroutine.yield(c) end`,
warmed up before measurement, `GC.GetAllocatedBytesForCurrentThread` over 5,000 resumes.
Before measurements were taken on the same machine and runtime before applying the
change; after measurements use the final code.

| Path | Before | After | Reduction |
| --- | ---: | ---: | ---: |
| Direct suspended resume, 1 arg | 160 B/op | 48 B/op | 112 B/op |
| Direct suspended resume, 2 args | 248 B/op | 136 B/op | 112 B/op |
| Direct suspended resume, 3 args | 280 B/op | 168 B/op | 112 B/op |
| Lua `coroutine.resume`, 1 argument | 296 B/op | 184 B/op | 112 B/op |
| Benchmark-like 1,000-step ping-pong chunk | 266,850 B/op | 155,018 B/op | 42% |

The remaining 48 B/op is the VM's per-contextful-callback `ScriptExecutionContext`
allocation; the yield request object itself no longer allocates after warmup.

Regression test `SuspendedResumeReusesProcessorYieldRequest` fails on the old path
(160 B/op, threshold 96 B) and passes with the reused request (48 B/op).
`PublicYieldWrapperKeepsIndependentRequestsInsideCoroutine` guards that a second
public-wrapper call cannot overwrite the first returned request.
`HostCreatedYieldRequestRetainsValuesAfterResume` guards that a host-owned
five-value request keeps its `ReturnValues` after the coroutine consumes it.

The new Lua fixture `RepeatedResumePreservesYieldArgumentTuples` exercises three
resumes with 3-, 3-, and 5-value yields and prints the preserved tuples. It matches
reference Lua 5.1–5.5 exactly. The test also guards that a reused request does not
leak values from an earlier yield.

## Verification

- Full TUnit suite: 16,350/16,350 passed.
- `CoroutineModule*` tests: 379/379; `CoroutineLifecycle*` tests: 126/126.
- Lua corpus: 5.1 1,034 matches / 0 mismatches; 5.2 818 / 0; 5.3 1,001 / 0;
  5.5 1,175 / 0; 5.4 1,122 / 2 pre-existing host-5.4.4 mismatches
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`, both present on `main`).
- CSharpier check and VM hot-path allocation lint passed.
- `check-platform-testhooks.sh` reports only git-ignored `scratch/` copies; no
  repository source changed.

## Files

- `src/runtime/WallstopStudios.NovaSharp.Interpreter/DataTypes/YieldRequest.cs`
- `src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/ProcessorCoroutines.cs`
- `src/runtime/WallstopStudios.NovaSharp.Interpreter/CoreLib/CoroutineModule.cs`
- `src/runtime/WallstopStudios.NovaSharp.Interpreter/Api/LuaValue.cs`
- `src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/CoroutineModuleTUnitTests.cs`
- `src/tests/WallstopStudios.NovaSharp.Interpreter.Tests/LuaFixtures/CoroutineModuleTUnitTests/RepeatedResumePreservesYieldArgumentTuples.lua`
  and `LuaFixtures/manifest.json` (generated corpus)
