namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution.ProcessorExecution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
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
    public sealed class CallStackItemPoolReuseTUnitTests
    {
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
    }
}
