namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution.ProcessorExecution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.Scopes;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Guards the pooled call-frame lifecycle: repeated calls must not leak local scopes or
    /// captured upvalues between frames.
    /// </summary>
    [global::TUnit.Core.NotInParallel(nameof(SharedPoolRegistry))]
    internal sealed class CallStackItemPoolReuseTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task FunctionPropertyRoundTripsClosureAndClearsOnReset()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            LuaValue function = script.DoString("return function() return 1 end");
            CallStackItem frame = new() { Function = function };

            await Assert
                .That(frame.Function.Type)
                .IsEqualTo(DataType.Function)
                .ConfigureAwait(false);
            await Assert
                .That(frame.Function.Function)
                .IsSameReferenceAs(function.Function)
                .ConfigureAwait(false);

            frame.Reset();

            await Assert.That(frame.Function.IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(frame.FunctionClosure).IsNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ResetClearsManuallyPopulatedScopeWhenNoBeginFnRan()
        {
            CallStackItem frame = new()
            {
                LocalScope = new[] { new ValueSlot(LuaValue.FromString("secret")) },
            };

            frame.Reset();

            await Assert.That(frame.LocalScope[0].IsActive).IsFalse().ConfigureAwait(false);
            await Assert.That(frame.LocalScope[0].Value.IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(frame.LocalScopeClearCount).IsLessThan(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ResetClearsEveryUsedScopeSlotInRetainedScope()
        {
            ValueSlot[] scope = new ValueSlot[CallStackItemPool.MaxRetainedLocalScopeSize];
            for (int i = 0; i < scope.Length; i++)
            {
                scope[i] = new ValueSlot(LuaValue.FromString("secret"));
            }

            CallStackItem frame = new() { LocalScope = scope, LocalScopeClearCount = scope.Length };

            frame.Reset();

            for (int i = 0; i < scope.Length; i++)
            {
                await Assert.That(frame.LocalScope[i].IsActive).IsFalse().ConfigureAwait(false);
                await Assert.That(frame.LocalScope[i].Value.IsNil).IsTrue().ConfigureAwait(false);
            }

            await Assert.That(frame.LocalScopeClearCount).IsLessThan(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ResetDropsRetainedLocalReferences()
        {
            CallStackItem frame = new()
            {
                LocalScope = new ValueSlot[CallStackItemPool.MaxRetainedLocalScopeSize],
                LocalScopeClearCount = CallStackItemPool.MaxRetainedLocalScopeSize,
            };
            WeakReference weakMarker = AttachMarkerToFirstSlot(frame);

            frame.Reset();

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            await Assert.That(weakMarker.IsAlive).IsFalse().ConfigureAwait(false);
            GC.KeepAlive(frame);
        }

        private static WeakReference AttachMarkerToFirstSlot(CallStackItem frame)
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            LuaValue marker = LuaValue.NewTable(script);
            WeakReference weakMarker = new(marker.Table);
            frame.LocalScope[0] = new ValueSlot(marker);
            return weakMarker;
        }

        [global::TUnit.Core.Test]
        public async Task ManualFrameResetKeepsDebugLocalsNil()
        {
            Script script = new(CoreModulePresets.Complete);
            LuaValue function = script.DoString(
                string.Concat(
                    "return function()\n",
                    "    if false then local x = 1 end\n",
                    "    return debug.getlocal(1, 1)\n",
                    "end\n"
                )
            );

            Processor processor = script.GetMainProcessorForTests();
            processor.TrimRetainedCallFrames();
            CallStackItemPool.Trim(PoolTrimLevel.Critical);
            CallStackItem manual = new() { LocalScope = new ValueSlot[16] };
            manual.LocalScope[0] = new ValueSlot(LuaValue.FromString("secret"));
            processor.PushCallStackFrameForTests(manual);
            processor.ClearCallStackForTests();

            LuaValue result = function.Function.Call();

            // The out-of-scope local's reported name is a separate debugger divergence;
            // this test only guards that the stale active value does not escape the pool.
            if (result.Type == DataType.Tuple)
            {
                await Assert.That(result.Tuple[1].IsNil).IsTrue().ConfigureAwait(false);
            }
            else
            {
                await Assert.That(result.IsNil).IsTrue().ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task DebugGetLocalReportsInScopeNilLocal(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"local function probe()
                    local x
                    return debug.getlocal(1, 1)
                end
                local name, value = probe()
                print(name, value)
                return name, value"
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].String).IsEqualTo("x").ConfigureAwait(false);
            await Assert.That(result.Tuple[1].IsNil).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RepeatedCallsKeepCapturedLocalsIsolated(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local function make(base)
                    local captured = {}
                    local function step(x)
                        local value = x + base
                        captured[#captured + 1] = function() return value + base end
                        return value
                    end
                    return step, captured
                end

                local step, captured = make(10)
                local total = 0
                for i = 1, 100 do
                    total = total + step(i)
                end

                local capturedTotal = 0
                for i = 1, #captured do
                    capturedTotal = capturedTotal + captured[i]()
                end

                assert(total == 6050, 'pooled frame totals')
                assert(capturedTotal == 7050, 'pooled frame captures')
                return total, capturedTotal
                "
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(2).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Number).IsEqualTo(6050d).ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(7050d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task DeepRecursionVarargsAndCapturedClosuresKeepFramesIsolated(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local function build(depth, marker)
                    local value = marker + depth
                    local closure = function() return value, depth end
                    if depth == 0 then
                        return closure, 1
                    end
                    local inner, count = build(depth - 1, marker + depth)
                    local innerValue, innerDepth = inner()
                    assert(innerDepth == depth - 1, 'captured depth')
                    return closure, count + (innerValue == value and 0 or 1)
                end

                local mismatches, total = 0, 0
                for i = 1, 50 do
                    local outer, count = build(20, i)
                    local value, depth = outer()
                    mismatches = mismatches + (value == i + 20 and 0 or 1)
                    mismatches = mismatches + (depth == 20 and 0 or 1)
                    total = total + count
                end

                return mismatches, total
                "
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Number).IsEqualTo(0d).ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(1000d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RetainedScopeResetSurvivesRecursiveReuse(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local function fourteen(x)
                    local a1, a2, a3, a4 = x + 1, x + 2, x + 3, x + 4
                    local a5, a6, a7, a8 = x + 5, x + 6, x + 7, x + 8
                    local a9, a10, a11, a12 = x + 9, x + 10, x + 11, x + 12
                    local total = a1 + a2 + a3 + a4 + a5 + a6 + a7 + a8 + a9 + a10 + a11 + a12
                    if x > 0 then
                        return total + fourteen(x - 1)
                    end
                    return total
                end

                local function tail(n, acc)
                    if n == 0 then
                        return acc
                    end
                    return tail(n - 1, acc + n)
                end

                local total = 0
                for _ = 1, 20 do
                    total = total + fourteen(8)
                end
                total = total + tail(10, 0)
                assert(total == 22735, 'retained scope total: ' .. tostring(total))
                return total
                "
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Number).ConfigureAwait(false);
            await Assert.That(result.Number).IsEqualTo(22735d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ActiveCallRetainsAndTrimsSpareFrames(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            int retainedDuringCall = -1;
            int retainedAfterTrim = -1;
            long retainedBytesBeforeTrim = -1;
            long retainedBytesAfterTrim = -1;
            script.Globals.Set(
                "probe",
                LuaValue.NewCallback(
                    script,
                    (context, args) =>
                    {
                        Processor processor = script.GetMainProcessorForTests();
                        retainedDuringCall = processor.RetainedCallFrameCountForTests;
                        retainedBytesBeforeTrim = script
                            .GetMemoryStatistics()
                            .EstimatedRetainedBytes;
                        script.TrimMemory(PoolTrimLevel.Critical);
                        retainedAfterTrim = processor.RetainedCallFrameCountForTests;
                        retainedBytesAfterTrim = script
                            .GetMemoryStatistics()
                            .EstimatedRetainedBytes;
                        return LuaValue.Nil;
                    },
                    "probe"
                )
            );

            LuaValue result = script.DoString(
                @"
                local probe = probe or function() end
                local function recurse(n)
                    if n == 0 then return 0 end
                    local value = recurse(n - 1)
                    if n == 32 then probe() end
                    return value + 1
                end
                return recurse(64)
                "
            );

            await Assert.That(result.AsInteger()).IsEqualTo(64).ConfigureAwait(false);
            await Assert.That(retainedDuringCall).IsGreaterThan(0).ConfigureAwait(false);
            await Assert.That(retainedDuringCall).IsLessThanOrEqualTo(32).ConfigureAwait(false);
            await Assert.That(retainedAfterTrim).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(retainedBytesAfterTrim)
                .IsLessThan(retainedBytesBeforeTrim)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        // Exact shared-pool assertions require serialization against every other test.
        [global::TUnit.Core.NotInParallel]
        [AllLuaVersions]
        public async Task TopLevelCallsRetainReusableFramesUntilTrimmed(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Processor processor = script.GetMainProcessorForTests();
            processor.TrimRetainedCallFrames();
            CallStackItemPool.Trim(PoolTrimLevel.Critical);

            LuaValue fixtureResult = script.DoString(
                @"
                function compute(a, b)
                    local sum = a + b
                    local doubled = sum * 2
                    return doubled
                end
                assert(compute(20, 1) == 42)
                return compute(20, 1)
                "
            );
            await Assert.That(fixtureResult.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            LuaValue function = script.Globals.Get("compute");

            int retainedAfterWarmup = processor.RetainedCallFrameCountForTests;
            await Assert.That(retainedAfterWarmup).IsGreaterThan(0).ConfigureAwait(false);
            await Assert
                .That(CallStackItemPool.GetStatistics().RetainedCount)
                .IsEqualTo(0)
                .ConfigureAwait(false);

            for (int i = 0; i < 8; i++)
            {
                long expected = (i + 21) * 2;
                LuaValue result = function.Function.Call(i + 20, 1);
                await Assert.That(result.AsInteger()).IsEqualTo(expected).ConfigureAwait(false);
            }

            await Assert
                .That(processor.RetainedCallFrameCountForTests)
                .IsEqualTo(retainedAfterWarmup)
                .ConfigureAwait(false);
            await Assert
                .That(CallStackItemPool.GetStatistics().RetainedCount)
                .IsEqualTo(0)
                .ConfigureAwait(false);

            script.TrimMemory(PoolTrimLevel.Idle);

            await Assert
                .That(processor.RetainedCallFrameCountForTests)
                .IsEqualTo(0)
                .ConfigureAwait(false);
            await Assert
                .That(CallStackItemPool.GetStatistics().RetainedCount)
                .IsEqualTo(retainedAfterWarmup)
                .ConfigureAwait(false);

            LuaValue afterIdleTrim = function.Function.Call(20, 1);
            await Assert.That(afterIdleTrim.AsInteger()).IsEqualTo(42).ConfigureAwait(false);

            int cacheCount = processor.RetainedCallFrameCountForTests;
            await Assert.That(cacheCount).IsGreaterThan(0).ConfigureAwait(false);
            CallStackItemPool.Trim(PoolTrimLevel.Critical);
            processor.TrimRetainedCallFrames();

            await Assert
                .That(processor.RetainedCallFrameCountForTests)
                .IsEqualTo(0)
                .ConfigureAwait(false);
            await Assert
                .That(CallStackItemPool.GetStatistics().RetainedCount)
                .IsEqualTo(cacheCount)
                .ConfigureAwait(false);

            CallStackItem[] drainedFrames = new CallStackItem[cacheCount];
            {
                using DeferredActionScope cleanup = DeferredActionScope.Run(() =>
                {
                    for (int i = 0; i < drainedFrames.Length; i++)
                    {
                        if (drainedFrames[i] != null)
                        {
                            CallStackItemPool.Return(drainedFrames[i]);
                        }
                    }

                    CallStackItemPool.Trim(PoolTrimLevel.Critical);
                });

                for (int i = 0; i < drainedFrames.Length; i++)
                {
                    CallStackItem frame = CallStackItemPool.Rent();
                    drainedFrames[i] = frame;
                    await Assert.That(frame.DebugEntryPoint).IsEqualTo(0).ConfigureAwait(false);
                    await Assert.That(frame.ErrorHandler).IsNull().ConfigureAwait(false);
                    await Assert
                        .That(frame.HasErrorHandlerBeforeUnwind)
                        .IsFalse()
                        .ConfigureAwait(false);
                    await Assert.That(frame.Function.IsNil).IsTrue().ConfigureAwait(false);
                    if (frame.LocalScope != null)
                    {
                        for (int slot = 0; slot < frame.LocalScope.Length; slot++)
                        {
                            await Assert
                                .That(frame.LocalScope[slot].IsActive)
                                .IsFalse()
                                .ConfigureAwait(false);
                            await Assert
                                .That(frame.LocalScope[slot].Value.IsNil)
                                .IsTrue()
                                .ConfigureAwait(false);
                        }
                    }
                }
            }

            LuaValue afterCriticalTrim = function.Function.Call(20, 1);
            await Assert.That(afterCriticalTrim.AsInteger()).IsEqualTo(42).ConfigureAwait(false);

            long retainedBytesBeforeCriticalTrim = script
                .GetMemoryStatistics()
                .EstimatedRetainedBytes;
            script.TrimMemory(PoolTrimLevel.Critical);
            await Assert
                .That(processor.RetainedCallFrameCountForTests)
                .IsEqualTo(0)
                .ConfigureAwait(false);
            await Assert
                .That(script.GetMemoryStatistics().EstimatedRetainedBytes)
                .IsLessThan(retainedBytesBeforeCriticalTrim)
                .ConfigureAwait(false);

            LuaValue afterFinalTrim = function.Function.Call(20, 1);
            await Assert.That(afterFinalTrim.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FinishedCoroutineDrainsSpareFrames(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue fixtureResult = script.DoString(
                @"
                local function inner(value)
                    local doubled = value * 2
                    return doubled
                end
                function replacement()
                    return 1
                end
                normal_co = coroutine.create(function()
                    local result = inner(21)
                    return result
                end)
                failing_co = coroutine.create(function()
                    local result = inner(21)
                    error('expected failure', 0)
                end)
                suspended_co = coroutine.create(function()
                    local result = inner(21)
                    coroutine.yield(result)
                    return 0
                end)
                local ok1, r1 = coroutine.resume(normal_co)
                assert(ok1 and r1 == 42)
                local ok2, e2 = coroutine.resume(failing_co)
                assert(not ok2 and tostring(e2):find('expected failure', 1, true))
                local ok3, r3 = coroutine.resume(suspended_co)
                assert(ok3 and r3 == 42)
                return 1
                "
            );
            await Assert.That(fixtureResult.AsInteger()).IsEqualTo(1).ConfigureAwait(false);

            LuaValue normal = script.Globals.Get("normal_co");
            await Assert
                .That(normal.Coroutine.State)
                .IsEqualTo(CoroutineState.Dead)
                .ConfigureAwait(false);
            await Assert
                .That(normal.Coroutine.GetProcessorForTests().RetainedCallFrameCountForTests)
                .IsEqualTo(0)
                .ConfigureAwait(false);

            LuaValue failing = script.Globals.Get("failing_co");
            await Assert
                .That(failing.Coroutine.State)
                .IsEqualTo(CoroutineState.Dead)
                .ConfigureAwait(false);
            await Assert
                .That(failing.Coroutine.GetProcessorForTests().RetainedCallFrameCountForTests)
                .IsEqualTo(0)
                .ConfigureAwait(false);

            LuaValue suspended = script.Globals.Get("suspended_co");
            Processor suspendedProcessor = suspended.Coroutine.GetProcessorForTests();
            await Assert
                .That(suspendedProcessor.RetainedCallFrameCountForTests)
                .IsGreaterThan(0)
                .ConfigureAwait(false);

            bool recycleAttempted = false;
            bool recycleRejected = false;
            string recycleError = null;
            ExecutionEndedDebugger debugger = new(() =>
            {
                if (recycleAttempted)
                {
                    return;
                }

                recycleAttempted = true;
                try
                {
                    script.RecycleCoroutine(suspended.Coroutine, script.Globals.Get("replacement"));
                }
                catch (InvalidOperationException exception)
                {
                    recycleRejected = true;
                    recycleError = exception.Message;
                }
            });
            script.AttachDebugger(debugger);

            LuaValue closeResult = suspended.Coroutine.Close();

            await Assert.That(closeResult.CastToBool()).IsTrue().ConfigureAwait(false);
            await Assert.That(recycleAttempted).IsTrue().ConfigureAwait(false);
            await Assert.That(recycleRejected).IsTrue().ConfigureAwait(false);
            await Assert
                .That(recycleError)
                .Contains("still finishing execution")
                .ConfigureAwait(false);
            await Assert
                .That(suspendedProcessor.RetainedCallFrameCountForTests)
                .IsEqualTo(0)
                .ConfigureAwait(false);

            LuaValue recycled = script.RecycleCoroutine(
                suspended.Coroutine,
                script.Globals.Get("replacement")
            );
            LuaValue recycledResult = recycled.Coroutine.Resume();
            await Assert.That(recycledResult.AsInteger()).IsEqualTo(1).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ConcurrentTrimDoesNotCorruptActiveCall()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            Processor processor = script.GetMainProcessorForTests();
            using ManualResetEventSlim started = new(false);
            using ManualResetEventSlim trimmed = new(false);
            using ManualResetEventSlim stop = new(false);
            bool trimmedWhileActive = false;
            Task trimmer = Task.Run(() =>
            {
                started.Wait();
                while (!stop.IsSet)
                {
                    processor.TrimRetainedCallFrames();
                    trimmed.Set();
                }
            });
            using DeferredActionScope cleanup = DeferredActionScope.Run(() =>
            {
                started.Set();
                stop.Set();
                trimmer.GetAwaiter().GetResult();
            });
            script.Globals.Set(
                "startTrimmer",
                LuaValue.NewCallback(
                    script,
                    (context, args) =>
                    {
                        started.Set();
                        trimmedWhileActive = trimmed.Wait(TimeSpan.FromSeconds(10));
                        return LuaValue.Nil;
                    },
                    "startTrimmer"
                )
            );

            LuaValue result = script.DoString(
                @"
                local startTrimmer = startTrimmer or function() end
                local function touch(n)
                    if n == 0 then return 0 end
                    return touch(n - 1)
                end
                local function recurse(n)
                    if n == 0 then return 0 end
                    local value = recurse(n - 1)
                    if n == 128 then
                        startTrimmer()
                        touch(32)
                    end
                    return value + 1
                end
                return recurse(256)
                "
            );

            await Assert.That(result.AsInteger()).IsEqualTo(256).ConfigureAwait(false);
            await Assert.That(trimmedWhileActive).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task CrossThreadTrimOfActiveCallDrainsAtNextFrameReturn()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            Processor processor = script.GetMainProcessorForTests();
            int retainedBeforeTrim = -1;
            int retainedAfterTrim = -1;
            bool requestedAfterTrim = false;
            int retainedLater = -1;
            bool requestedLater = true;
            script.Globals.Set(
                "trimFromAnotherThread",
                LuaValue.NewCallback(
                    script,
                    (context, args) =>
                    {
                        retainedBeforeTrim = processor.RetainedCallFrameCountForTests;
                        TrimOnDedicatedThread(processor);
                        retainedAfterTrim = processor.RetainedCallFrameCountForTests;
                        requestedAfterTrim = processor.CallFrameTrimRequestedForTests;
                        return LuaValue.Nil;
                    },
                    "trimFromAnotherThread"
                )
            );
            script.Globals.Set(
                "probe",
                LuaValue.NewCallback(
                    script,
                    (context, args) =>
                    {
                        retainedLater = processor.RetainedCallFrameCountForTests;
                        requestedLater = processor.CallFrameTrimRequestedForTests;
                        return LuaValue.Nil;
                    },
                    "probe"
                )
            );

            LuaValue result = script.DoString(
                @"
                local trimFromAnotherThread = trimFromAnotherThread or function() end
                local probe = probe or function() end
                local function recurse(n)
                    if n == 0 then return 0 end
                    local value = recurse(n - 1)
                    if n == 32 then trimFromAnotherThread() end
                    if n == 40 then probe() end
                    return value + 1
                end
                return recurse(64)
                "
            );

            // The executing thread owns the cache, so the other thread only leaves a request.
            await Assert.That(result.AsInteger()).IsEqualTo(64).ConfigureAwait(false);
            await Assert.That(retainedBeforeTrim).IsGreaterThan(8).ConfigureAwait(false);
            await Assert
                .That(retainedAfterTrim)
                .IsEqualTo(retainedBeforeTrim)
                .ConfigureAwait(false);
            await Assert.That(requestedAfterTrim).IsTrue().ConfigureAwait(false);

            // The next frame return drains it; only frames returned since then are retained.
            await Assert.That(requestedLater).IsFalse().ConfigureAwait(false);
            await Assert.That(retainedLater).IsLessThanOrEqualTo(8).ConfigureAwait(false);
            await Assert
                .That(processor.CallFrameTrimRequestedForTests)
                .IsFalse()
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CrossThreadTrimDrainsSuspendedCoroutineImmediately(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue coroutineValue = script.DoString(
                @"
                local function burn(n)
                    if n == 0 then return 0 end
                    return burn(n - 1) + 1
                end
                local co = coroutine.create(function()
                    burn(16)
                    coroutine.yield()
                    return burn(4)
                end)
                assert(coroutine.resume(co))
                return co
                "
            );
            Processor processor = coroutineValue.Coroutine.GetProcessorForTests();
            int retainedWhileSuspended = processor.RetainedCallFrameCountForTests;

            TrimOnDedicatedThread(processor);

            await Assert.That(retainedWhileSuspended).IsGreaterThan(0).ConfigureAwait(false);
            await Assert
                .That(processor.RetainedCallFrameCountForTests)
                .IsEqualTo(0)
                .ConfigureAwait(false);
            await Assert
                .That(processor.CallFrameTrimRequestedForTests)
                .IsFalse()
                .ConfigureAwait(false);

            // The drained coroutine still resumes and completes normally.
            LuaValue resumed = coroutineValue.Coroutine.Resume();
            await Assert.That(resumed.AsInteger()).IsEqualTo(4).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task DebuggerReentryAfterExecutionEndsKeepsProcessorHeldUntilLastLeave()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            script.Options.CheckThreadAccess = true;
            Processor processor = script.GetMainProcessorForTests();
            bool reentered = false;
            LuaValue reentryResult = LuaValue.Nil;
            bool trimRequestedAfterReentry = false;
            InvalidOperationException crossThreadEntryError = null;
            ExecutionEndedDebugger debugger = new(() =>
            {
                if (reentered)
                {
                    return;
                }

                reentered = true;
                LuaValue burn = script.Globals.Get("burn");
                reentryResult = script.Call(burn, 8);

                // The re-entered call has left while the outer leave is still running, so the
                // processor is still held: a trim from another thread only leaves a request and
                // another thread cannot enter.
                TrimOnDedicatedThread(processor);
                trimRequestedAfterReentry = processor.CallFrameTrimRequestedForTests;
                Thread intruder = new(() =>
                {
                    try
                    {
                        script.Call(burn, 1);
                    }
                    catch (InvalidOperationException ex)
                    {
                        crossThreadEntryError = ex;
                    }
                });
                intruder.Start();
                intruder.Join();
            });
            script.AttachDebugger(debugger);

            LuaValue result = script.DoString(
                @"
                function burn(n)
                    if n == 0 then return 0 end
                    return burn(n - 1) + 1
                end
                return burn(16)
                "
            );

            await Assert.That(result.AsInteger()).IsEqualTo(16).ConfigureAwait(false);
            await Assert.That(reentered).IsTrue().ConfigureAwait(false);
            await Assert.That(reentryResult.AsInteger()).IsEqualTo(8).ConfigureAwait(false);
            await Assert.That(trimRequestedAfterReentry).IsTrue().ConfigureAwait(false);
            await Assert.That(crossThreadEntryError).IsNotNull().ConfigureAwait(false);

            // The last leave honors the request and releases the processor.
            await Assert
                .That(processor.CallFrameTrimRequestedForTests)
                .IsFalse()
                .ConfigureAwait(false);
            await Assert
                .That(script.Call(script.Globals.Get("burn"), 2).AsInteger())
                .IsEqualTo(2)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Trims from a thread that is guaranteed not to be the caller's (a task could be inlined
        /// onto the waiting thread and take the executing-thread path instead).
        /// </summary>
        private static void TrimOnDedicatedThread(Processor processor)
        {
            Thread trimmer = new(processor.TrimRetainedCallFrames);
            trimmer.Start();
            trimmer.Join();
        }

        /// <summary>
        /// Runs a host action when execution ends, the point where a debugger can re-enter.
        /// </summary>
        private sealed class ExecutionEndedDebugger : IDebugger
        {
            private readonly Action _onExecutionEnded;

            public ExecutionEndedDebugger(Action onExecutionEnded)
            {
                _onExecutionEnded = onExecutionEnded;
            }

            public void SetSourceCode(SourceCode sourceCode) { }

            public void SetByteCode(string[] byteCode) { }

            public DebuggerCaps GetDebuggerCaps() => DebuggerCaps.CanDebugSourceCode;

            public void SetDebugService(DebugService debugService) { }

            public bool IsPauseRequested() => false;

            public DebuggerAction GetAction(int instructionPointer, SourceRef sourceRef) =>
                new() { Action = DebuggerAction.ActionType.Run };

            public void SignalExecutionEnded() => _onExecutionEnded();

            public void Update(WatchType watchType, IEnumerable<WatchItem> watchItems) { }

            public IReadOnlyList<DynamicExpression> GetWatchItems() =>
                Array.Empty<DynamicExpression>();

            public bool SignalRuntimeException(ScriptRuntimeException ex) => false;

            public void RefreshBreakpoints(IEnumerable<SourceRef> refs) { }
        }
    }
}
