namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Reflection;
    using System.Reflection.Emit;
    using System.Runtime.InteropServices;
    using System.Threading;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class CoroutineModuleTUnitTests
    {
        private static readonly OpCode[] SingleByteOpCodes = new OpCode[256];
        private static readonly OpCode[] MultiByteOpCodes = new OpCode[256];

        static CoroutineModuleTUnitTests()
        {
            FieldInfo[] fields = typeof(OpCodes).GetFields(
                BindingFlags.Public | BindingFlags.Static
            );
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].GetValue(null) is not OpCode opCode)
                {
                    continue;
                }

                ushort value = unchecked((ushort)opCode.Value);
                if (value < 0x100)
                {
                    SingleByteOpCodes[value] = opCode;
                }
                else if ((value & 0xff00) == 0xfe00)
                {
                    MultiByteOpCodes[value & 0xff] = opCode;
                }
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RegisteredCallbacksAndWrappedFunctionsUseArgumentViews(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            Table coroutineTable = script.Globals.Get("coroutine").Table;
            List<string> callbackNames = new()
            {
                "create",
                "wrap",
                "resume",
                "yield",
                "running",
                "status",
            };

            if (version >= LuaCompatibilityVersion.Lua53)
            {
                callbackNames.Add("isyieldable");
            }

            if (version >= LuaCompatibilityVersion.Lua54)
            {
                callbackNames.Add("close");
            }

            for (int i = 0; i < callbackNames.Count; i++)
            {
                string callbackName = callbackNames[i];
                CallbackFunction callback = coroutineTable.Get(callbackName).Callback;
                await Assert
                    .That(
                        callback.HasArgumentViewCallback
                            || callback.HasArgumentViewNoContextCallback
                    )
                    .IsTrue()
                    .Because($"coroutine.{callbackName} should use stack-only arguments")
                    .ConfigureAwait(false);
            }

            LuaValue results = script.DoString(
                @"
wrapped = coroutine.wrap(function(value)
    coroutine.yield(value)
    return value + 1
end)

local first = wrapped(41)
local second = wrapped(41)
return first, second
"
            );
            CallbackFunction wrapped = script.Globals.Get("wrapped").Callback;

            await Assert
                .That(wrapped.HasArgumentViewNoContextCallback)
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(results.Tuple[0].Number).IsEqualTo(41d).ConfigureAwait(false);
            await Assert.That(results.Tuple[1].Number).IsEqualTo(42d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumePreservesLuaErrorValues(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local original = {}
                local co = coroutine.create(function() error(original) end)
                local ok, e = coroutine.resume(co)

                local co2 = coroutine.create(function() error('boom') end)
                local ok2, e2 = coroutine.resume(co2)

                local co3 = coroutine.create(function() error(nil) end)
                local ok3, e3 = coroutine.resume(co3)

                print('table', ok, rawequal(original, e), type(e))
                print('string', ok2, type(e2), e2:find('boom') ~= nil)
                print('nil', ok3, type(e3), e3)

                return
                    ok, rawequal(original, e), type(e),
                    ok2, type(e2), e2:find('boom') ~= nil,
                    ok3, type(e3), e3
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].String).IsEqualTo("table").ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[4].String).IsEqualTo("string").ConfigureAwait(false);
            await Assert.That(result.Tuple[5].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[6].Boolean).IsFalse().ConfigureAwait(false);
            if (UsesNoErrorObjectMarker(version))
            {
                await Assert.That(result.Tuple[7].String).IsEqualTo("string").ConfigureAwait(false);
                await Assert
                    .That(result.Tuple[8].String)
                    .IsEqualTo("<no error object>")
                    .ConfigureAwait(false);
            }
            else
            {
                await Assert.That(result.Tuple[7].String).IsEqualTo("nil").ConfigureAwait(false);
                await Assert.That(result.Tuple[8].IsNil).IsTrue().ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task CloseReturnsThePreservedLuaErrorValue(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local original = {}
                local co = coroutine.create(function() error(original) end)
                local ok, e = coroutine.resume(co)
                local closed, closeError = coroutine.close(co)

                print('close', ok, rawequal(original, e), closed, rawequal(original, closeError), type(closeError))

                return ok, rawequal(original, e), closed, rawequal(original, closeError), type(closeError)
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[4].String).IsEqualTo("table").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task CloseReportsFailureForNilErrorValue(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local co = coroutine.create(function() error(nil) end)
                local ok, e = coroutine.resume(co)
                local closed, closeError = coroutine.close(co)

                print('nil', ok, type(e), closed, type(closeError), closeError)

                return ok, type(e), closed, type(closeError), closeError
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Boolean).IsFalse().ConfigureAwait(false);
            if (UsesNoErrorObjectMarker(version))
            {
                await Assert.That(result.Tuple[1].String).IsEqualTo("string").ConfigureAwait(false);
                await Assert.That(result.Tuple[3].String).IsEqualTo("string").ConfigureAwait(false);
                await Assert
                    .That(result.Tuple[4].String)
                    .IsEqualTo("<no error object>")
                    .ConfigureAwait(false);
            }
            else
            {
                await Assert.That(result.Tuple[1].String).IsEqualTo("nil").ConfigureAwait(false);
                await Assert.That(result.Tuple[3].String).IsEqualTo("nil").ConfigureAwait(false);
                await Assert.That(result.Tuple[4].IsNil).IsTrue().ConfigureAwait(false);
            }
        }

        // =====================================================
        // coroutine.running() Tests (Version-specific behavior)
        // Lua 5.1: returns only the coroutine
        // Lua 5.2+: returns (coroutine, isMain)
        // =====================================================

        /// <summary>
        /// Verifies that Lua 5.2+ mode returns (coroutine, isMain) from coroutine.running() in main thread.
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task RunningFromMainReturnsMainCoroutine(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue runningFunc = script.Globals.Get("coroutine").Table.Get("running");

            LuaValue result = script.Call(runningFunc);

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsGreaterThanOrEqualTo(2).ConfigureAwait(false);

            LuaValue coroutineValue = result.Tuple[0];
            LuaValue isMain = result.Tuple[1];

            await Assert.That(coroutineValue.Type).IsEqualTo(DataType.Thread).ConfigureAwait(false);
            await Assert
                .That(coroutineValue.Coroutine.State)
                .IsEqualTo(CoroutineState.Main)
                .ConfigureAwait(false);
            await Assert.That(isMain.Type).IsEqualTo(DataType.Boolean).ConfigureAwait(false);
            await Assert.That(isMain.Boolean).IsTrue().ConfigureAwait(false);
        }

        /// <summary>
        /// Verifies that Lua 5.2+ mode returns isMain=false inside a coroutine.
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task RunningInsideCoroutineReturnsFalse(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function runningCheck()
                    local _, isMain = coroutine.running()
                    return isMain
                end
            "
            );

            LuaValue coroutineValue = script.CreateCoroutineValue(
                script.Globals.Get("runningCheck")
            );
            LuaValue result = coroutineValue.Coroutine.Resume();

            await Assert.That(result.Type).IsEqualTo(DataType.Boolean).ConfigureAwait(false);
            await Assert.That(result.Boolean).IsFalse().ConfigureAwait(false);
        }

        // =====================================================
        // coroutine.status() Tests (All versions)
        // =====================================================

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StatusReflectsLifecycleAndForceSuspendedStates(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function compute()
                    local sum = 0
                    for i = 1, 200 do
                        sum = sum + i
                    end
                    return sum
                end
            "
            );

            LuaValue statusFunc = script.Globals.Get("coroutine").Table.Get("status");
            LuaValue coroutineValue = script.CreateCoroutineValue(script.Globals.Get("compute"));

            LuaValue initialStatus = script.Call(statusFunc, coroutineValue);
            await Assert.That(initialStatus.String).IsEqualTo("suspended").ConfigureAwait(false);

            coroutineValue.Coroutine.AutoYieldCounter = 1;
            LuaValue forced = coroutineValue.Coroutine.Resume();
            await Assert.That(forced.Type).IsEqualTo(DataType.YieldRequest).ConfigureAwait(false);
            await Assert.That(forced.YieldRequest.Forced).IsTrue().ConfigureAwait(false);

            LuaValue suspendedStatus = script.Call(statusFunc, coroutineValue);
            await Assert.That(suspendedStatus.String).IsEqualTo("suspended").ConfigureAwait(false);

            coroutineValue.Coroutine.AutoYieldCounter = 0;
            LuaValue final = coroutineValue.Coroutine.Resume();
            await Assert.That(final.Type).IsEqualTo(DataType.Number).ConfigureAwait(false);

            LuaValue deadStatus = script.Call(statusFunc, coroutineValue);
            await Assert.That(deadStatus.String).IsEqualTo("dead").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StatusReturnsRunningForActiveCoroutine(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function queryRunningStatus()
                    local current = select(1, coroutine.running())
                    return coroutine.status(current)
                end
            "
            );

            LuaValue coroutineValue = script.CreateCoroutineValue(
                script.Globals.Get("queryRunningStatus")
            );
            LuaValue result = coroutineValue.Coroutine.Resume();

            await Assert.That(result.Type).IsEqualTo(DataType.String).ConfigureAwait(false);
            await Assert.That(result.String).IsEqualTo("running").ConfigureAwait(false);
        }

        /// <summary>
        /// Tests that coroutine.status() on the main coroutine returns 'normal' when called from a child.
        /// Note: This test requires Lua 5.2+ because coroutine.running() returns nil from main in Lua 5.1.
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task StatusReturnsNormalWhenInspectingMainFromChild(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                local mainCoroutine = select(1, coroutine.running())

                function queryMainStatus()
                    return coroutine.status(mainCoroutine)
                end
            "
            );

            LuaValue coroutineValue = script.CreateCoroutineValue(
                script.Globals.Get("queryMainStatus")
            );
            LuaValue result = coroutineValue.Coroutine.Resume();

            await Assert.That(result.Type).IsEqualTo(DataType.String).ConfigureAwait(false);
            await Assert.That(result.String).IsEqualTo("normal").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StatusThrowsForUnknownStates(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function idle()
                    return 1
                end
            "
            );

            LuaValue statusFunc = script.Globals.Get("coroutine").Table.Get("status");
            LuaValue coroutineValue = script.CreateCoroutineValue(script.Globals.Get("idle"));

            coroutineValue.Coroutine.ForceStateForTests((CoroutineState)0);

            InternalErrorException exception = Assert.Throws<InternalErrorException>(() =>
                script.Call(statusFunc, coroutineValue)
            );

            await Assert
                .That(exception.Message)
                .Contains("Unexpected coroutine state")
                .ConfigureAwait(false);
        }

        // =====================================================
        // coroutine.wrap() and coroutine.create() Tests (All versions)
        // =====================================================

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WrapRequiresFunctionArgument(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue wrapFunc = script.Globals.Get("coroutine").Table.Get("wrap");

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(wrapFunc, LuaValue.NewNumber(1))
            );

            await Assert
                .That(exception.Message)
                .Contains("bad argument #1 to 'wrap'")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CreateRequiresFunctionArgument(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue createFunc = script.Globals.Get("coroutine").Table.Get("create");

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(createFunc, LuaValue.NewString("oops"))
            );

            await Assert
                .That(exception.Message)
                .Contains("bad argument #1 to 'create'")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WrapReturnsFunctionThatResumesCoroutine(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function buildWrapper()
                    return coroutine.wrap(function()
                        for i = 1, 3 do
                            coroutine.yield(i)
                        end
                        return 'done'
                    end)
                end
            "
            );

            LuaValue wrapper = script.Call(script.Globals.Get("buildWrapper"));
            await Assert.That(wrapper.Type).IsEqualTo(DataType.ClrFunction).ConfigureAwait(false);

            LuaValue first = script.Call(wrapper);
            LuaValue second = script.Call(wrapper);
            LuaValue third = script.Call(wrapper);
            LuaValue final = script.Call(wrapper);

            await Assert.That(first.Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(second.Number).IsEqualTo(2d).ConfigureAwait(false);
            await Assert.That(third.Number).IsEqualTo(3d).ConfigureAwait(false);
            await Assert.That(final.String).IsEqualTo("done").ConfigureAwait(false);
        }

        // =====================================================
        // coroutine.resume() Tests (All versions)
        // =====================================================

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumeFlattensResultsAndReportsSuccess(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function generator()
                    coroutine.yield('yielded', 42)
                    return 7, 8
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(script.Globals.Get("generator"));

            LuaValue first = script.Call(resumeFunc, coroutineValue);
            await Assert.That(first.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(first.Tuple.Length).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(first.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(first.Tuple[1].String).IsEqualTo("yielded").ConfigureAwait(false);
            await Assert.That(first.Tuple[2].Number).IsEqualTo(42d).ConfigureAwait(false);

            LuaValue second = script.Call(resumeFunc, coroutineValue);
            await Assert.That(second.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(second.Tuple[1].Number).IsEqualTo(7d).ConfigureAwait(false);
            await Assert.That(second.Tuple[2].Number).IsEqualTo(8d).ConfigureAwait(false);

            // The first result must not alias a reused resume/result tuple.
            await Assert.That(first.Tuple[1].String).IsEqualTo("yielded").ConfigureAwait(false);
            await Assert.That(first.Tuple[2].Number).IsEqualTo(42d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumeReportsErrorsAsFalseWithMessage(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function explode()
                    error('boom', 0)
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(script.Globals.Get("explode"));

            LuaValue result = script.Call(resumeFunc, coroutineValue);
            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).Contains("boom").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumeRequiresThreadArgument(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(resumeFunc, LuaValue.NewString("oops"))
            );

            await Assert
                .That(exception.Message)
                .Contains("bad argument #1 to 'resume'")
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Tests that resume flattens nested tuple results. This test uses coroutine.running()
        /// which returns 2 values in Lua 5.2+ (coroutine, isMain), so the total result is 4 values.
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task ResumeFlattensNestedTupleResults(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function returningTuple()
                    return 'tag', coroutine.running()
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(
                script.Globals.Get("returningTuple")
            );

            LuaValue result = script.Call(resumeFunc, coroutineValue);

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(4).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("tag").ConfigureAwait(false);
            await Assert
                .That(result.Tuple[2].Type)
                .IsEqualTo(DataType.Thread)
                .ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsFalse().ConfigureAwait(false);
        }

        /// <summary>
        /// Tests that resume flattens nested tuple results in Lua 5.1 mode.
        /// In Lua 5.1, coroutine.running() returns only 1 value, so the total result is 3 values.
        /// </summary>
        [global::TUnit.Core.Test]
        [Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task ResumeFlattensNestedTupleResultsLua51(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function returningTuple()
                    return 'tag', coroutine.running()
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(
                script.Globals.Get("returningTuple")
            );

            LuaValue result = script.Call(resumeFunc, coroutineValue);

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            // Lua 5.1: coroutine.running() returns only 1 value (the coroutine)
            await Assert.That(result.Tuple.Length).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("tag").ConfigureAwait(false);
            await Assert
                .That(result.Tuple[2].Type)
                .IsEqualTo(DataType.Thread)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumeDeeplyNestedTuplesAreFlattened(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function buildDeepCoroutine()
                    local function deepest()
                        return 'deep', 'value'
                    end

                    local function middle()
                        return coroutine.resume(coroutine.create(deepest))
                    end

                    local function top()
                        return 'top', coroutine.resume(coroutine.create(middle))
                    end

                    return coroutine.create(top)
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.Call(script.Globals.Get("buildDeepCoroutine"));

            LuaValue result = script.Call(resumeFunc, coroutineValue);

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(6).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("top").ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[4].String).IsEqualTo("deep").ConfigureAwait(false);
            await Assert.That(result.Tuple[5].String).IsEqualTo("value").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumeForwardsArgumentsToCoroutine(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function sum(...)
                    local total = 0
                    for i = 1, select('#', ...) do
                        total = total + select(i, ...)
                    end
                    return total
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(script.Globals.Get("sum"));

            LuaValue result = script.Call(
                resumeFunc,
                coroutineValue,
                LuaValue.NewNumber(2),
                LuaValue.NewNumber(3),
                LuaValue.NewNumber(5)
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(2).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(10d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RepeatedResumePreservesYieldArgumentTuples(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local co = coroutine.create(function()
                    local a, b, c = coroutine.yield(10, 20, 30)
                    local d, e, f, g, h = coroutine.yield(a, b, c)
                    return d, e, f, g, h
                end)

                local ok1, a1, b1, c1 = coroutine.resume(co)
                local ok2, a2, b2, c2 = coroutine.resume(co, 1, 2, 3)
                local ok3, d, e, f, g, h = coroutine.resume(co, 4, 5, 6, 7, 8)

                print(ok1, a1, b1, c1, ok2, a2, b2, c2, ok3, d, e, f, g, h)
                return ok1, a1, b1, c1, ok2, a2, b2, c2, ok3, d, e, f, g, h
            "
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(14).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(10d).ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Number).IsEqualTo(20d).ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Number).IsEqualTo(30d).ConfigureAwait(false);
            await Assert.That(result.Tuple[4].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[5].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(result.Tuple[6].Number).IsEqualTo(2d).ConfigureAwait(false);
            await Assert.That(result.Tuple[7].Number).IsEqualTo(3d).ConfigureAwait(false);
            await Assert.That(result.Tuple[8].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[9].Number).IsEqualTo(4d).ConfigureAwait(false);
            await Assert.That(result.Tuple[10].Number).IsEqualTo(5d).ConfigureAwait(false);
            await Assert.That(result.Tuple[11].Number).IsEqualTo(6d).ConfigureAwait(false);
            await Assert.That(result.Tuple[12].Number).IsEqualTo(7d).ConfigureAwait(false);
            await Assert.That(result.Tuple[13].Number).IsEqualTo(8d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RegisteredYieldCallbackKeepsIndependentRequestsWhenInvokedDirectly(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue yieldCallback = script.Globals.Get("coroutine").Table.Get("yield");
            LuaValue hostYield = LuaValue.NewCallback(
                (context, _) =>
                {
                    LuaValue first = yieldCallback.Callback.Invoke(
                        context,
                        new[] { LuaValue.NewNumber(1) },
                        isMethodCall: false
                    );
                    yieldCallback.Callback.Invoke(
                        context,
                        new[] { LuaValue.NewNumber(2) },
                        isMethodCall: false
                    );
                    return first;
                },
                "hostYield"
            );
            script.Globals.Set("hostYield", hostYield);

            LuaValue chunk = script.LoadString(
                @"
                local co = coroutine.create(function() return hostYield() end)
                local ok, value = coroutine.resume(co)
                return ok, value
                "
            );
            LuaValue result = script.Call(chunk);

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(1d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task HostCreatedYieldRequestRetainsValuesAfterResume(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue retainedRequest = LuaValue.Nil;
            LuaValue hostYield = LuaValue.NewCallback(
                (_, _) =>
                {
                    retainedRequest = LuaValue.NewYieldReq(
                        new[]
                        {
                            LuaValue.NewNumber(1),
                            LuaValue.NewNumber(2),
                            LuaValue.NewNumber(3),
                            LuaValue.NewNumber(4),
                            LuaValue.NewNumber(5),
                        }
                    );
                    return retainedRequest;
                },
                "hostYield"
            );
            script.Globals.Set("hostYield", hostYield);

            LuaValue chunk = script.LoadString(
                @"
                local co = coroutine.create(function() return hostYield() end)
                local ok, a, b, c, d, e = coroutine.resume(co)
                return ok, a, b, c, d, e
                "
            );
            LuaValue result = script.Call(chunk);

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(result.Tuple[5].Number).IsEqualTo(5d).ConfigureAwait(false);

            ReadOnlyMemory<LuaValue> values = retainedRequest.YieldRequest.ReturnValues;
            await Assert.That(values.Length).IsEqualTo(5).ConfigureAwait(false);
            await Assert.That(values.Span[0].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(values.Span[4].Number).IsEqualTo(5d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumeZeroValueYieldReturnsOnlyStatus(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local co = coroutine.create(function()
                    coroutine.yield()
                end)

                return select('#', coroutine.resume(co))
            "
            );

            await Assert.That(result.Number).IsEqualTo(1d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WrapZeroValueYieldReturnsNoValues(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local wrapped = coroutine.wrap(function()
                    coroutine.yield()
                    return 'done'
                end)

                local yieldCount = select('#', wrapped())
                local finalCount = select('#', wrapped())
                return yieldCount, finalCount
            "
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Number).IsEqualTo(0d).ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(1d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ResumeAndWrapDispatchThroughFixedArityCoroutinePaths()
        {
            MethodInfo getArray = RequireMethod(
                typeof(CallbackArgumentsView),
                nameof(CallbackArgumentsView.GetArray),
                typeof(int)
            );
            MethodInfo tryGetSpan = RequireMethod(
                typeof(CallbackArgumentsView),
                nameof(CallbackArgumentsView.TryGetSpan),
                typeof(ReadOnlySpan<LuaValue>).MakeByRefType()
            );
            MethodInfo moduleResume = RequireMethod(
                typeof(CoroutineModule),
                nameof(CoroutineModule.Resume),
                typeof(ScriptExecutionContext).MakeByRefType(),
                typeof(CallbackArgumentsView).MakeByRefType()
            );
            MethodInfo helper = RequireMethod(
                typeof(CoroutineModule),
                "ResumeCoroutineWithArguments",
                BindingFlags.NonPublic | BindingFlags.Static,
                typeof(Coroutine),
                typeof(CallbackArgumentsView).MakeByRefType(),
                typeof(int)
            );
            MethodInfo wrappedHelper = RequireMethod(
                typeof(CoroutineModule),
                "ResumeWrappedCoroutine",
                BindingFlags.NonPublic | BindingFlags.Static,
                typeof(Coroutine),
                typeof(CallbackArgumentsView).MakeByRefType()
            );
            MethodInfo resumeOne = RequireMethod(
                typeof(Coroutine),
                nameof(Coroutine.ResumeValues),
                typeof(LuaValue)
            );
            MethodInfo resumeTwo = RequireMethod(
                typeof(Coroutine),
                nameof(Coroutine.ResumeValues),
                typeof(LuaValue),
                typeof(LuaValue)
            );
            MethodInfo resumeThree = RequireMethod(
                typeof(Coroutine),
                nameof(Coroutine.ResumeValues),
                typeof(LuaValue),
                typeof(LuaValue),
                typeof(LuaValue)
            );
            MethodInfo resumeFour = RequireMethod(
                typeof(Coroutine),
                nameof(Coroutine.ResumeValues),
                typeof(LuaValue),
                typeof(LuaValue),
                typeof(LuaValue),
                typeof(LuaValue)
            );

            await Assert
                .That(CountMethodCalls(moduleResume, getArray))
                .IsEqualTo(0)
                .ConfigureAwait(false);
            await Assert
                .That(CountMethodCalls(moduleResume, helper))
                .IsEqualTo(1)
                .ConfigureAwait(false);
            await Assert
                .That(CountMethodCalls(wrappedHelper, helper))
                .IsEqualTo(1)
                .ConfigureAwait(false);

            await Assert
                .That(CountMethodCalls(helper, getArray))
                .IsEqualTo(1)
                .ConfigureAwait(false);
            await Assert
                .That(CountMethodCalls(helper, resumeOne))
                .IsEqualTo(1)
                .ConfigureAwait(false);
            await Assert
                .That(CountMethodCalls(helper, resumeTwo))
                .IsEqualTo(1)
                .ConfigureAwait(false);
            await Assert
                .That(CountMethodCalls(helper, resumeThree))
                .IsEqualTo(1)
                .ConfigureAwait(false);
            await Assert
                .That(CountMethodCalls(helper, resumeFour))
                .IsEqualTo(1)
                .ConfigureAwait(false);
            await Assert
                .That(CountMethodCalls(helper, tryGetSpan))
                .IsEqualTo(1)
                .ConfigureAwait(false);

            List<MethodInfo> nestedMethods = GetCoroutineModuleNestedMethods();
            int nestedGetArrayCalls = 0;
            int nestedHelperCalls = 0;
            for (int i = 0; i < nestedMethods.Count; i++)
            {
                MethodInfo method = nestedMethods[i];
                nestedGetArrayCalls += CountMethodCalls(method, getArray);
                nestedHelperCalls += CountMethodCalls(method, helper);
            }

            await Assert.That(nestedGetArrayCalls).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(nestedHelperCalls).IsEqualTo(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task MultiValueCoroutineRoundTripAvoidsResumeAndResultTupleAllocations(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue run = script.LoadString(
                @"
                return function(n)
                    local co = coroutine.create(function()
                        local a, b, c = 0, 0, 0
                        while true do
                            a, b, c = coroutine.yield(a, b, c)
                        end
                    end)
                    for i = 1, n do
                        local ok, a, b, c = coroutine.resume(co, i, i + 1, i + 2)
                        if not ok then error(a) end
                    end
                end
                "
            );
            LuaValue function = script.Call(run);
            script.Call(function, 32);

            const int iterations = 2048;
            long before = GC.GetAllocatedBytesForCurrentThread();
            script.Call(function, iterations);
            long bytesPerResume = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;

            await Assert
                .That(bytesPerResume)
                .IsLessThan(160L)
                .Because(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"warmed three-value coroutine round trip allocated {bytesPerResume} B/resume; "
                    )
                        + "resume arguments and the status tuple should borrow processor storage, "
                        + "while the multi-value yield result owns one tuple for concurrency safety"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumeFlattensTrailingTupleResults(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.Globals["buildNestedResult"] = LuaValue.NewCallback(
                (_, _) =>
                {
                    LuaValue nested = LuaValue.NewTuple(
                        LuaValue.NewString("inner-value"),
                        LuaValue.NewNumber(99)
                    );
                    return LuaValue.NewTuple(LuaValue.NewString("outer"), nested);
                }
            );

            script.DoString(
                @"
                function invokeNestedBuilder()
                    return buildNestedResult()
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(
                script.Globals.Get("invokeNestedBuilder")
            );

            LuaValue result = script.Call(resumeFunc, coroutineValue);

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(4).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("outer").ConfigureAwait(false);
            await Assert
                .That(result.Tuple[2].String)
                .IsEqualTo("inner-value")
                .ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Number).IsEqualTo(99d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumePreservesTupleExpandedYieldArguments(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function buildYieldValues()
                    return 'expanded-a', 'expanded-b'
                end

                function yieldExpanded()
                    coroutine.yield('head', buildYieldValues())
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(
                script.Globals.Get("yieldExpanded")
            );

            LuaValue result = script.Call(resumeFunc, coroutineValue);

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(4).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("head").ConfigureAwait(false);
            await Assert.That(result.Tuple[2].String).IsEqualTo("expanded-a").ConfigureAwait(false);
            await Assert.That(result.Tuple[3].String).IsEqualTo("expanded-b").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task YieldPreservesZeroThroughFiveValues(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaFixtureHelper fixture = LuaFixtureHelper.ForCallingTest<CoroutineModuleTUnitTests>();

            LuaValue result = fixture.RunFixture(script);
            string expected =
                "true|true,10|true,10,20|true,10,20,30|true,10,20,30,40|"
                + "true,10,20,30,40,50|true,0:2;1:3;2:4;3:5;4:6;5:7";

            await Assert.That(result.String).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RepeatedYieldShrinksAndGrowsReturnArity(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaFixtureHelper fixture = LuaFixtureHelper.ForCallingTest<CoroutineModuleTUnitTests>();

            LuaValue result = fixture.RunFixture(script);
            string expected =
                "6|true|a|b|c|d|e\n"
                + "2|true|only\n"
                + "1|true\n"
                + "3|true|x|y\n"
                + "2|true|done\n"
                + "dead\n"
                + "---\n"
                + "6|true|p|q|r|s|t\n"
                + "2|true|one\n"
                + "1|true\n"
                + "4|true|head|u|v\n"
                + "2|true|done2\n"
                + "dead";

            await Assert.That(result.String).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WrapForwardsArgumentsToCoroutineFunction(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function buildConcatWrapper()
                    return coroutine.wrap(function(a, b, c)
                        return table.concat({a, b, c}, '-')
                    end)
                end
            "
            );

            LuaValue wrapper = script.Call(script.Globals.Get("buildConcatWrapper"));
            LuaValue result = script.Call(
                wrapper,
                LuaValue.NewString("alpha"),
                LuaValue.NewString("beta"),
                LuaValue.NewString("gamma")
            );

            await Assert.That(result.String).IsEqualTo("alpha-beta-gamma").ConfigureAwait(false);
        }

        private static List<MethodInfo> GetCoroutineModuleNestedMethods()
        {
            Type[] nestedTypes = typeof(CoroutineModule).GetNestedTypes(BindingFlags.NonPublic);
            List<MethodInfo> methods = new(nestedTypes.Length);
            const BindingFlags flags =
                BindingFlags.Public
                | BindingFlags.NonPublic
                | BindingFlags.Instance
                | BindingFlags.Static
                | BindingFlags.DeclaredOnly;

            for (int i = 0; i < nestedTypes.Length; i++)
            {
                MethodInfo[] declaredMethods = nestedTypes[i].GetMethods(flags);
                for (int j = 0; j < declaredMethods.Length; j++)
                {
                    methods.Add(declaredMethods[j]);
                }
            }

            return methods;
        }

        private static MethodInfo RequireMethod(
            Type type,
            string name,
            params Type[] parameterTypes
        )
        {
            const BindingFlags flags =
                BindingFlags.Public
                | BindingFlags.NonPublic
                | BindingFlags.Instance
                | BindingFlags.Static;
            return RequireMethod(type, name, flags, parameterTypes);
        }

        private static MethodInfo RequireMethod(
            Type type,
            string name,
            BindingFlags bindingFlags,
            params Type[] parameterTypes
        )
        {
            MethodInfo method = type.GetMethod(name, bindingFlags, null, parameterTypes, null);
            if (method == null)
            {
                throw new MissingMethodException(type.FullName, name);
            }

            return method;
        }

        private static int CountMethodCalls(MethodInfo method, MethodInfo target)
        {
            MethodBody body = method.GetMethodBody();
            byte[] il = body?.GetILAsByteArray() ?? Array.Empty<byte>();
            Module module = method.Module;
            Type[] typeArguments = method.DeclaringType?.GetGenericArguments() ?? Type.EmptyTypes;
            Type[] methodArguments = method.GetGenericArguments();
            int count = 0;

            for (int offset = 0; offset < il.Length; )
            {
                OpCode opCode = ReadOpCode(il, ref offset);
                if (opCode.OperandType == OperandType.InlineMethod)
                {
                    int token = BitConverter.ToInt32(il, offset);
                    offset += sizeof(int);
                    MethodBase resolved = module.ResolveMethod(
                        token,
                        typeArguments,
                        methodArguments
                    );
                    if (
                        resolved.Module == target.Module
                        && resolved.MetadataToken == target.MetadataToken
                    )
                    {
                        count++;
                    }
                    continue;
                }

                offset += GetOperandSize(opCode.OperandType, il, offset);
            }

            return count;
        }

        private static OpCode ReadOpCode(byte[] il, ref int offset)
        {
            byte value = il[offset++];
            if (value == 0xfe)
            {
                return MultiByteOpCodes[il[offset++]];
            }

            return SingleByteOpCodes[value];
        }

        private static int GetOperandSize(OperandType operandType, byte[] il, int offset)
        {
            switch (operandType)
            {
                case OperandType.InlineNone:
                    return 0;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    return 1;
                case OperandType.InlineVar:
                    return 2;
                case OperandType.InlineBrTarget:
                case OperandType.InlineField:
                case OperandType.InlineI:
                case OperandType.InlineSig:
                case OperandType.InlineString:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                case OperandType.ShortInlineR:
                    return 4;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    return 8;
                case OperandType.InlineSwitch:
                    int targetCount = BitConverter.ToInt32(il, offset);
                    return sizeof(int) + (targetCount * sizeof(int));
                default:
                    throw new NotSupportedException($"Unsupported IL operand type: {operandType}");
            }
        }

        // =====================================================
        // coroutine.isyieldable() Tests (Lua 5.3+ only)
        // This function was added in Lua 5.3
        // =====================================================

        /// <summary>
        /// Tests that coroutine.isyieldable() returns false when called from the main coroutine.
        /// This function was added in Lua 5.3.
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task IsYieldableReturnsFalseOnMainCoroutine(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue isYieldableFunc = script.Globals.Get("coroutine").Table.Get("isyieldable");

            LuaValue result = script.Call(isYieldableFunc);

            await Assert.That(result.Type).IsEqualTo(DataType.Boolean).ConfigureAwait(false);
            await Assert.That(result.Boolean).IsFalse().ConfigureAwait(false);
        }

        /// <summary>
        /// Tests that coroutine.isyieldable() is nil in Lua 5.1 and 5.2 (function doesn't exist).
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsUntil(LuaCompatibilityVersion.Lua52)]
        public async Task IsYieldableShouldBeNilInPreLua53(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue isYieldableFunc = script.Globals.Get("coroutine").Table.Get("isyieldable");

            await Assert.That(isYieldableFunc.IsNil).IsTrue().ConfigureAwait(false);
        }

        /// <summary>
        /// Tests that coroutine.isyieldable() returns true when called inside a coroutine.
        /// This function was added in Lua 5.3.
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task IsYieldableReturnsTrueInsideCoroutine(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function buildYieldableChecker()
                    return coroutine.wrap(function()
                        return coroutine.isyieldable()
                    end)
                end
            "
            );

            LuaValue wrapperBuilder = script.Globals.Get("buildYieldableChecker");
            LuaValue wrapper = script.Call(wrapperBuilder);
            LuaValue result = script.Call(wrapper);

            await Assert.That(result.Type).IsEqualTo(DataType.Boolean).ConfigureAwait(false);
            await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
        }

        // =====================================================
        // Error Propagation Tests (All versions)
        // =====================================================

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WrapPropagatesErrorsToCaller(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function buildErrorWrapper()
                    return coroutine.wrap(function()
                        error('wrap boom', 0)
                    end)
                end
            "
            );

            LuaValue wrapper = script.Call(script.Globals.Get("buildErrorWrapper"));

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(wrapper)
            );

            await Assert.That(exception.Message).Contains("wrap boom").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task WrapPreservesRejectedResumeInsideCloseHandler(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local wrapper
                local observed
                wrapper = coroutine.wrap(function()
                    local pending <close> = setmetatable({}, {
                        __close = function()
                            local ok, err = pcall(wrapper)
                            observed = tostring(ok) .. ':' .. tostring(err) .. ':' .. type(err)
                        end
                    })
                    coroutine.yield('pause')
                    error('boom', 0)
                end)

                local first = wrapper()
                local ok, err = pcall(wrapper)

                print('first', first)
                print('second', ok, err)
                print('observed', observed)

                return first, ok, err, observed
                "
            );

            await Assert.That(result.Tuple[0].String).IsEqualTo("pause");
            await Assert.That(result.Tuple[1].Boolean).IsFalse();
            await Assert.That(result.Tuple[2].String).IsEqualTo("boom");
            await Assert
                .That(result.Tuple[3].String)
                .IsEqualTo("false:cannot resume non-suspended coroutine:string");
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task WrapClosesFailedCoroutineAndUsesHandlerError(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local log = {}
                local wrapped = coroutine.wrap(function()
                    local pending <close> = setmetatable({}, {
                        __close = function(_, err)
                            log[#log + 1] = 'first:' .. tostring(err)
                        end
                    })
                    error('boom', 0)
                end)

                local ok, err = pcall(wrapped)

                local replacement = coroutine.wrap(function()
                    local pending <close> = setmetatable({}, {
                        __close = function(_, err)
                            log[#log + 1] = 'second:' .. tostring(err)
                            error('closeboom', 0)
                        end
                    })
                    error('original', 0)
                end)

                local ok2, err2 = pcall(replacement)

                print('first', ok, err, #log, log[1])
                print('second', ok2, err2, #log, log[2])

                return ok, err, ok2, err2, #log, log[1], log[2]
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsFalse();
            await Assert.That(result.Tuple[1].String).IsEqualTo("boom");
            await Assert.That(result.Tuple[2].Boolean).IsFalse();
            await Assert.That(result.Tuple[3].String).IsEqualTo("closeboom");
            await Assert.That(result.Tuple[4].Number).IsEqualTo(2);
            await Assert.That(result.Tuple[5].String).IsEqualTo("first:boom");
            await Assert.That(result.Tuple[6].String).IsEqualTo("second:original");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WrapPropagatesErrorsAfterYield(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function buildDelayedErrorWrapper()
                    return coroutine.wrap(function()
                        coroutine.yield('first')
                        error('wrap later', 0)
                    end)
                end
            "
            );

            LuaValue wrapper = script.Call(script.Globals.Get("buildDelayedErrorWrapper"));
            LuaValue first = script.Call(wrapper);

            await Assert.That(first.Type).IsEqualTo(DataType.String).ConfigureAwait(false);
            await Assert.That(first.String).IsEqualTo("first").ConfigureAwait(false);

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(wrapper)
            );

            await Assert.That(exception.Message).Contains("wrap later").ConfigureAwait(false);
        }

        // =====================================================
        // Force Suspend and Auto-Yield Tests (All versions)
        // =====================================================

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ResumeForceSuspendedCoroutineRejectsArguments(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function heavy()
                    local sum = 0
                    for i = 1, 200 do
                        sum = sum + i
                    end
                    return sum
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(script.Globals.Get("heavy"));
            coroutineValue.Coroutine.AutoYieldCounter = 1;

            LuaValue first = script.Call(resumeFunc, coroutineValue);
            await Assert.That(first.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(first.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert
                .That(first.Tuple[1].Type)
                .IsEqualTo(DataType.YieldRequest)
                .ConfigureAwait(false);
            await Assert.That(first.Tuple[1].YieldRequest.Forced).IsTrue().ConfigureAwait(false);

            ArgumentException exception = Assert.Throws<ArgumentException>(() =>
                script.Call(resumeFunc, coroutineValue, LuaValue.NewNumber(42))
            );

            await Assert
                .That(exception.Message)
                .Contains("args must be empty")
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Tests that coroutine.isyieldable() returns false inside a CLR callback.
        /// This function was added in Lua 5.3.
        /// </summary>
        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task IsYieldableReturnsFalseInsideClrCallback(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue isYieldableFunc = script.Globals.Get("coroutine").Table.Get("isyieldable");

            script.Globals["clrCheck"] = LuaValue.NewCallback(
                (context, _) =>
                {
                    LuaValue value = context.Call(isYieldableFunc);
                    return value;
                }
            );

            script.DoString(
                @"
                function invokeClrCheck()
                    return clrCheck()
                end
            "
            );

            LuaValue result = script.Call(script.Globals.Get("invokeClrCheck"));

            await Assert.That(result.Type).IsEqualTo(DataType.Boolean).ConfigureAwait(false);
            await Assert.That(result.Boolean).IsFalse().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task PcallClrCallbackInsideCoroutineUnwindsLocally(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local task = coroutine.create(function()
                    local ok, err = pcall(string.gsub, 'abc', 'b', function()
                        error('rep', 0)
                    end)
                    return ok, err
                end)

                local resumed, ok, err = coroutine.resume(task)

                print('resume', resumed, ok, err)

                return resumed, ok, err
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].String).IsEqualTo("rep").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task PcallClrCallbackRunsLocalCloseBeforeReturning(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local seen
                local task = coroutine.create(function()
                    local ok, err = pcall(string.gsub, 'abc', 'b', function()
                        local pending <close> = setmetatable({}, {
                            __close = function(_, closeError) seen = closeError end
                        })
                        error('rep', 0)
                    end)
                    return ok, err, seen
                end)

                local resumed, ok, err, observed = coroutine.resume(task)

                print('resume', resumed, ok, err, observed)

                return resumed, ok, err, observed
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].String).IsEqualTo("rep").ConfigureAwait(false);
            await Assert.That(result.Tuple[3].String).IsEqualTo("rep").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task ClrCallbackErrorDefersLocalCloseUntilCoroutineClose(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local seen
                local task = coroutine.create(function()
                    string.gsub('abc', 'b', function()
                        local pending <close> = setmetatable({}, {
                            __close = function(_, closeError) seen = closeError end
                        })
                        error('rep', 0)
                    end)
                end)

                local resumed, resumeError = coroutine.resume(task)
                local before = seen
                local closed, closeError = coroutine.close(task)

                print('resume', resumed, resumeError, before)
                print('close', closed, closeError, seen)

                return resumed, resumeError, before, closed, closeError, seen
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("rep").ConfigureAwait(false);
            await Assert.That(result.Tuple[2].IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[4].String).IsEqualTo("rep").ConfigureAwait(false);
            await Assert.That(result.Tuple[5].String).IsEqualTo("rep").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task SortComparatorErrorDefersLocalCloseUntilCoroutineClose(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local seen
                local task = coroutine.create(function()
                    table.sort({ 3, 1, 2 }, function()
                        local pending <close> = setmetatable({}, {
                            __close = function(_, closeError) seen = closeError end
                        })
                        error('cmp', 0)
                    end)
                end)

                local resumed, resumeError = coroutine.resume(task)
                local before = seen
                local closed, closeError = coroutine.close(task)

                print('resume', resumed, resumeError, before)
                print('close', closed, closeError, seen)

                return resumed, resumeError, before, closed, closeError, seen
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("cmp").ConfigureAwait(false);
            await Assert.That(result.Tuple[2].IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[4].String).IsEqualTo("cmp").ConfigureAwait(false);
            await Assert.That(result.Tuple[5].String).IsEqualTo("cmp").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task CallableTablePrintMetamethodErrorDefersLocalCloseUntilCoroutineClose(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local seen
                local callable = setmetatable({}, {
                    __call = function()
                        local pending <close> = setmetatable({}, {
                            __close = function(_, closeError) seen = closeError end
                        })
                        error('print-call', 0)
                    end
                })
                local value = setmetatable({}, { __tostring = callable })
                local task = coroutine.create(function()
                    print(value)
                end)

                local resumed, resumeError = coroutine.resume(task)
                local before = seen
                local closed, closeError = coroutine.close(task)

                return resumed, resumeError, before, closed, closeError, seen
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("print-call").ConfigureAwait(false);
            await Assert.That(result.Tuple[2].IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[4].String).IsEqualTo("print-call").ConfigureAwait(false);
            await Assert.That(result.Tuple[5].String).IsEqualTo("print-call").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task FormatCallableTableMetamethodErrorDefersLocalCloseUntilCoroutineClose(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local seen
                local callable = setmetatable({}, {
                    __call = function()
                        local pending <close> = setmetatable({}, {
                            __close = function(_, closeError) seen = closeError end
                        })
                        error('format-call', 0)
                    end
                })
                local value = setmetatable({}, { __tostring = callable })
                local task = coroutine.create(function()
                    return string.format('%s', value)
                end)

                local resumed, resumeError = coroutine.resume(task)
                local before = seen
                local closed, closeError = coroutine.close(task)

                return resumed, resumeError, before, closed, closeError, seen
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert
                .That(result.Tuple[1].String)
                .IsEqualTo("format-call")
                .ConfigureAwait(false);
            await Assert.That(result.Tuple[2].IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsFalse().ConfigureAwait(false);
            await Assert
                .That(result.Tuple[4].String)
                .IsEqualTo("format-call")
                .ConfigureAwait(false);
            await Assert
                .That(result.Tuple[5].String)
                .IsEqualTo("format-call")
                .ConfigureAwait(false);
        }

        // =====================================================
        // pcall/xpcall with Coroutines Tests (All versions, except isyieldable tests)
        // =====================================================

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WrapWithPcallCapturesErrors(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function buildPcallWrapper()
                    return coroutine.wrap(function()
                        error('wrapped failure', 0)
                    end)
                end
            "
            );

            LuaValue wrapper = script.Call(script.Globals.Get("buildPcallWrapper"));
            LuaValue pcall = script.Globals.Get("pcall");
            LuaValue result = script.Call(pcall, wrapper);

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsGreaterThanOrEqualTo(2).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert
                .That(result.Tuple[1].String)
                .Contains("wrapped failure")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WrapWithPcallReturnsYieldedValues(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function buildYieldingWrapper()
                    local step = 0
                    return coroutine.wrap(function()
                        step = step + 1
                        coroutine.yield('first')
                        return 'complete', step
                    end)
                end
            "
            );

            LuaValue wrapper = script.Call(script.Globals.Get("buildYieldingWrapper"));
            LuaValue pcall = script.Globals.Get("pcall");

            LuaValue first = script.Call(pcall, wrapper);
            await Assert.That(first.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(first.Tuple[1].String).IsEqualTo("first").ConfigureAwait(false);

            LuaValue second = script.Call(pcall, wrapper);
            await Assert.That(second.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(second.Tuple[1].String).IsEqualTo("complete").ConfigureAwait(false);
            await Assert.That(second.Tuple[2].Number).IsEqualTo(1d).ConfigureAwait(false);
        }

        /// <summary>
        /// Tests that coroutine.isyieldable() returns true inside pcall within a coroutine.
        /// This function was added in Lua 5.3.
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task IsYieldableInsidePcallWithinCoroutine(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function pcallyield()
                    return coroutine.isyieldable()
                end

                function run_pcall_inside_coroutine()
                    local ok, value = pcall(pcallyield)
                    return ok, value
                end
            "
            );

            LuaValue coroutineValue = script.CreateCoroutineValue(
                script.Globals.Get("run_pcall_inside_coroutine")
            );
            LuaValue result = coroutineValue.Coroutine.Resume();

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert
                .That(result.Tuple[1].Type)
                .IsEqualTo(DataType.Boolean)
                .ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WrapWithPcallHandlesTailCalls(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function tail_target(...)
                    return 'tail', ...
                end

                function build_tail_wrapper()
                    return coroutine.wrap(function(...)
                        return tail_target(...)
                    end)
                end
            "
            );

            LuaValue wrapper = script.Call(script.Globals.Get("build_tail_wrapper"));
            LuaValue pcall = script.Globals.Get("pcall");

            LuaValue result = script.Call(
                pcall,
                wrapper,
                LuaValue.NewString("alpha"),
                LuaValue.NewNumber(42)
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("tail").ConfigureAwait(false);
            await Assert.That(result.Tuple[2].String).IsEqualTo("alpha").ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Number).IsEqualTo(42d).ConfigureAwait(false);
        }

        /// <summary>
        /// Tests that coroutine.isyieldable() returns false inside xpcall error handler.
        /// This function was added in Lua 5.3.
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task IsYieldableInsideXpcallErrorHandlerWithinCoroutine(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                handlerYieldable = nil

                function error_handler(err)
                    handlerYieldable = coroutine.isyieldable()
                    return err
                end

                function run_xpcall_inside_coroutine()
                    return xpcall(function()
                        error('boom', 0)
                    end, error_handler)
                end
            "
            );

            LuaValue statusFunc = script.Globals.Get("coroutine").Table.Get("status");
            LuaValue coroutineValue = script.CreateCoroutineValue(
                script.Globals.Get("run_xpcall_inside_coroutine")
            );

            LuaValue result = coroutineValue.Coroutine.Resume();
            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).Contains("boom").ConfigureAwait(false);

            LuaValue status = script.Call(statusFunc, coroutineValue);
            await Assert.That(status.String).IsEqualTo("dead").ConfigureAwait(false);

            LuaValue handlerYieldable = script.Globals.Get("handlerYieldable");
            await Assert
                .That(handlerYieldable.Type)
                .IsEqualTo(DataType.Boolean)
                .ConfigureAwait(false);
            await Assert.That(handlerYieldable.Boolean).IsFalse().ConfigureAwait(false);
        }

        // =====================================================
        // Nested Coroutines and Status Tests (All versions)
        // =====================================================

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CoroutineStatusRemainsAccurateAfterNestedResumes(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                loggedStatuses = {}

                function outerCoroutine()
                    local inner = coroutine.create(function()
                        coroutine.yield('inner-yield')
                        return 'inner-done'
                    end)

                    local ok, value = coroutine.resume(inner)
                    table.insert(loggedStatuses, coroutine.status(inner))
                    coroutine.yield('outer-yield')
                    table.insert(loggedStatuses, coroutine.status(inner))
                    ok, value = coroutine.resume(inner)
                    table.insert(loggedStatuses, coroutine.status(inner))
                    return value
                end
            "
            );

            LuaValue statusFunc = script.Globals.Get("coroutine").Table.Get("status");
            LuaValue coroutineValue = script.CreateCoroutineValue(
                script.Globals.Get("outerCoroutine")
            );

            LuaValue firstYield = coroutineValue.Coroutine.Resume();
            await Assert.That(firstYield.Type).IsEqualTo(DataType.String).ConfigureAwait(false);
            await Assert.That(firstYield.String).IsEqualTo("outer-yield").ConfigureAwait(false);

            LuaValue outerStatusAfterYield = script.Call(statusFunc, coroutineValue);
            await Assert
                .That(outerStatusAfterYield.String)
                .IsEqualTo("suspended")
                .ConfigureAwait(false);

            LuaValue secondResume = coroutineValue.Coroutine.Resume();
            await Assert.That(secondResume.Type).IsEqualTo(DataType.String).ConfigureAwait(false);
            await Assert.That(secondResume.String).IsEqualTo("inner-done").ConfigureAwait(false);

            LuaValue outerStatusAfterCompletion = script.Call(statusFunc, coroutineValue);
            await Assert
                .That(outerStatusAfterCompletion.String)
                .IsEqualTo("dead")
                .ConfigureAwait(false);

            LuaValue loggedStatuses = script.Globals.Get("loggedStatuses");
            await Assert.That(loggedStatuses.Type).IsEqualTo(DataType.Table).ConfigureAwait(false);
            await Assert.That(loggedStatuses.Table.Length).IsEqualTo(3).ConfigureAwait(false);
            await Assert
                .That(loggedStatuses.Table.Get(1).String)
                .IsEqualTo("suspended")
                .ConfigureAwait(false);
            await Assert
                .That(loggedStatuses.Table.Get(2).String)
                .IsEqualTo("suspended")
                .ConfigureAwait(false);
            await Assert
                .That(loggedStatuses.Table.Get(3).String)
                .IsEqualTo("dead")
                .ConfigureAwait(false);
        }

        // =====================================================
        // Threading and Concurrency Tests (All versions)
        // =====================================================

        /// <summary>
        /// Tests that attempting to resume a coroutine from a different thread while it's
        /// already running throws InvalidOperationException. This validates thread-safety
        /// guarantees of the interpreter.
        /// </summary>
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumeFromDifferentThreadThrowsInvalidOperation(
            LuaCompatibilityVersion version
        )
        {
            // Use TaskCompletionSource for async signaling without blocking threads
            TaskCompletionSource<bool> callbackEntered = new(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            TaskCompletionSource<bool> allowCompletion = new(
                TaskCreationOptions.RunContinuationsAsynchronously
            );

            Script script = new Script(version, CoreModulePresets.Complete);

            script.Globals["waitForSignal"] = LuaValue.NewCallback(
                (_, _) =>
                {
                    callbackEntered.TrySetResult(true);
                    // Block until we're allowed to complete
                    allowCompletion.Task.GetAwaiter().GetResult();
                    return LuaValue.Nil;
                }
            );

            script.DoString(
                @"
                function pause()
                    waitForSignal()
                    return 'done'
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(script.Globals.Get("pause"));

            // Start background task - use ConfigureAwait(false) to ensure continuation runs on thread pool
            Task<LuaValue> background = Task.Run(() => script.Call(resumeFunc, coroutineValue));

            // Wait for the callback to be invoked with timeout
            using CancellationTokenSource cts = new(TimeSpan.FromSeconds(10));
            try
            {
                await callbackEntered.Task.WaitAsync(cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Cleanup and fail with diagnostic info
                allowCompletion.TrySetResult(true);
                throw new TimeoutException(
                    $"Timeout waiting for callback. Background task status: {background.Status}"
                );
            }

            // Now try to resume from this thread - should throw
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
                script.Call(resumeFunc, coroutineValue)
            );

            await Assert
                .That(exception.Message)
                .Contains("Cannot enter the same NovaSharp processor")
                .ConfigureAwait(false);

            // Allow the background task to complete
            allowCompletion.TrySetResult(true);

            LuaValue result = await background.ConfigureAwait(false);
            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("done").ConfigureAwait(false);
        }

        /// <summary>
        /// Tests that multiple concurrent threads trying to resume the same coroutine
        /// results in only one succeeding and the others throwing InvalidOperationException.
        /// </summary>
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task MultipleConcurrentResumeAttemptsOnlyOneSucceeds(
            LuaCompatibilityVersion version
        )
        {
            const int ConcurrentThreads = 4;

            TaskCompletionSource<bool> callbackEntered = new(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            TaskCompletionSource<bool> allowCompletion = new(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            TaskCompletionSource<bool> startSignal = new(
                TaskCreationOptions.RunContinuationsAsynchronously
            );

            int successCount = 0;
            int failureCount = 0;
            int callbackEnterCount = 0;
            int completedAttempts = 0;
            InvalidOperationException caughtException = null;
            int readyCount = 0;
            string[] outcomes = new string[ConcurrentThreads];

            Script script = new Script(version, CoreModulePresets.Complete);

            script.Globals["waitForSignal"] = LuaValue.NewCallback(
                (_, _) =>
                {
                    Interlocked.Increment(ref callbackEnterCount);
                    callbackEntered.TrySetResult(true);
                    allowCompletion.Task.GetAwaiter().GetResult();
                    return LuaValue.Nil;
                }
            );

            script.DoString(
                @"
                function pause()
                    waitForSignal()
                    return 'done'
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(script.Globals.Get("pause"));

            Task[] tasks = new Task[ConcurrentThreads];
            for (int i = 0; i < ConcurrentThreads; i++)
            {
                int taskIndex = i;
                tasks[i] = Task.Run(async () =>
                {
                    int threadId = Environment.CurrentManagedThreadId;
                    Interlocked.Increment(ref readyCount);
                    await startSignal.Task.ConfigureAwait(false);

                    try
                    {
                        LuaValue result = script.Call(resumeFunc, coroutineValue);
                        Interlocked.Increment(ref successCount);
                        outcomes[taskIndex] = string.Create(
                            CultureInfo.InvariantCulture,
                            $"success thread={threadId} type={result.Type}"
                        );
                        Interlocked.Increment(ref completedAttempts);
                    }
                    catch (InvalidOperationException ex)
                    {
                        Interlocked.Increment(ref failureCount);
                        Interlocked.CompareExchange(ref caughtException, ex, null);
                        outcomes[taskIndex] = string.Create(
                            CultureInfo.InvariantCulture,
                            $"invalid-operation thread={threadId} message={ex.Message}"
                        );
                        Interlocked.Increment(ref completedAttempts);
                    }
                    catch (Exception ex)
                    {
                        outcomes[taskIndex] = string.Create(
                            CultureInfo.InvariantCulture,
                            $"unexpected {ex.GetType().Name} thread={threadId} message={ex.Message}"
                        );
                        Interlocked.Increment(ref completedAttempts);
                        throw;
                    }
                });
            }

            // Wait for all threads to be ready (simple spin-wait for task startup)
            using CancellationTokenSource cts = new(TimeSpan.FromSeconds(10));
            while (Volatile.Read(ref readyCount) < ConcurrentThreads)
            {
                cts.Token.ThrowIfCancellationRequested();
                await Task.Yield();
            }

            // Release all threads simultaneously
            startSignal.TrySetResult(true);

            try
            {
                // Wait for one resume to enter the coroutine and block in the callback.
                await callbackEntered.Task.WaitAsync(cts.Token).ConfigureAwait(false);

                // Keep that winning resume blocked until the other ready tasks have attempted entry.
                while (Volatile.Read(ref completedAttempts) < ConcurrentThreads - 1)
                {
                    cts.Token.ThrowIfCancellationRequested();
                    await Task.Delay(1, cts.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException ex)
            {
                allowCompletion.TrySetResult(true);
                try
                {
                    await Task.WhenAll(tasks)
                        .WaitAsync(TimeSpan.FromSeconds(2))
                        .ConfigureAwait(false);
                }
                catch (TimeoutException) { }

                throw new TimeoutException(
                    BuildConcurrentResumeDiagnostics(
                        ConcurrentThreads,
                        successCount,
                        failureCount,
                        callbackEnterCount,
                        completedAttempts,
                        outcomes
                    ),
                    ex
                );
            }

            // Allow completion
            allowCompletion.TrySetResult(true);

            // Wait for all tasks to complete
            await Task.WhenAll(tasks).ConfigureAwait(false);

            string diagnostics = BuildConcurrentResumeDiagnostics(
                ConcurrentThreads,
                successCount,
                failureCount,
                callbackEnterCount,
                completedAttempts,
                outcomes
            );

            // Exactly one thread should have succeeded
            await Assert.That(successCount).IsEqualTo(1).Because(diagnostics).ConfigureAwait(false);

            // All other threads should have failed with InvalidOperationException
            await Assert
                .That(failureCount)
                .IsEqualTo(ConcurrentThreads - 1)
                .Because(diagnostics)
                .ConfigureAwait(false);

            // Verify the exception message
            await Assert.That(caughtException).IsNotNull().ConfigureAwait(false);
            await Assert
                .That(caughtException.Message)
                .Contains("Cannot enter the same NovaSharp processor")
                .ConfigureAwait(false);
        }

        private static string BuildConcurrentResumeDiagnostics(
            int concurrentThreads,
            int successCount,
            int failureCount,
            int callbackEnterCount,
            int completedAttempts,
            string[] outcomes
        )
        {
            string[] outcomeDescriptions = new string[outcomes.Length];
            for (int i = 0; i < outcomes.Length; i++)
            {
                outcomeDescriptions[i] = outcomes[i] ?? "pending";
            }

            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "Expected exactly one thread to succeed. Threads={0}; successes={1}; failures={2}; callbackEntries={3}; completedAttempts={4}; outcomes=[{5}]",
                concurrentThreads,
                successCount,
                failureCount,
                callbackEnterCount,
                completedAttempts,
                string.Join("; ", outcomeDescriptions)
            );
        }

        /// <summary>
        /// Tests that separate Script instances can execute concurrently on different threads
        /// without interference. Each script has its own processor and state.
        /// </summary>
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task SeparateScriptInstancesCanRunConcurrently(LuaCompatibilityVersion version)
        {
            const int ConcurrentScripts = 4;

            TaskCompletionSource<bool> proceedSignal = new(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            int readyCount = 0;
            int completionCount = 0;
            ScriptRuntimeException caughtException = null;

            Task<int>[] tasks = new Task<int>[ConcurrentScripts];
            for (int i = 0; i < ConcurrentScripts; i++)
            {
                int scriptIndex = i;
                tasks[i] = Task.Run(() =>
                {
                    try
                    {
                        Script script = new Script(version, CoreModulePresets.Complete);
                        script.Globals["scriptIndex"] = LuaValue.NewNumber(scriptIndex);
                        script.Globals["waitForProceed"] = LuaValue.NewCallback(
                            (_, _) =>
                            {
                                Interlocked.Increment(ref readyCount);
                                proceedSignal.Task.GetAwaiter().GetResult();
                                return LuaValue.Nil;
                            }
                        );

                        LuaValue result = script.DoString(
                            @"
                            waitForProceed()
                            local sum = 0
                            for i = 1, 100 do
                                sum = sum + i
                            end
                            return scriptIndex * 1000 + sum
                        "
                        );

                        Interlocked.Increment(ref completionCount);
                        return (int)result.Number;
                    }
                    catch (ScriptRuntimeException ex)
                    {
                        Interlocked.CompareExchange(ref caughtException, ex, null);
                        return -1;
                    }
                });
            }

            // Wait for all scripts to reach the synchronization point
            using CancellationTokenSource cts = new(TimeSpan.FromSeconds(10));
            while (Volatile.Read(ref readyCount) < ConcurrentScripts)
            {
                cts.Token.ThrowIfCancellationRequested();
                await Task.Delay(1, cts.Token).ConfigureAwait(false);
            }

            // Release all scripts to proceed
            proceedSignal.TrySetResult(true);

            // Wait for all tasks to complete
            int[] results = await Task.WhenAll(tasks).ConfigureAwait(false);

            // All scripts should have completed successfully
            await Assert.That(completionCount).IsEqualTo(ConcurrentScripts).ConfigureAwait(false);

            await Assert.That(caughtException).IsNull().ConfigureAwait(false);

            // Verify each script computed the correct result
            // sum(1..100) = 5050, so result = scriptIndex * 1000 + 5050
            for (int i = 0; i < ConcurrentScripts; i++)
            {
                int expectedResult = i * 1000 + 5050;
                await Assert.That(results[i]).IsEqualTo(expectedResult).ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumeDeadCoroutineReturnsErrorTuple(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                function finish()
                    return 'completed'
                end
            "
            );

            LuaValue resumeFunc = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue coroutineValue = script.CreateCoroutineValue(script.Globals.Get("finish"));

            LuaValue first = script.Call(resumeFunc, coroutineValue);
            await Assert.That(first.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);

            LuaValue result = script.Call(resumeFunc, coroutineValue);
            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert
                .That(result.Tuple[1].String)
                .Contains("cannot resume dead coroutine")
                .ConfigureAwait(false);
        }

        // =====================================================
        // coroutine.yield() Tests (All versions)
        // =====================================================

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task NestedResumeAndYieldTuplesPreserveValues(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local seen
                local function sink(a, b) seen = { a, b } end

                local co = coroutine.create(function()
                    sink(coroutine.yield(), coroutine.yield())
                end)
                assert(coroutine.resume(co, 10))
                assert(coroutine.resume(co, 20))
                assert(coroutine.resume(co, 30))
                assert(seen[1] == 20 and seen[2] == 30)

                local good = coroutine.create(function() coroutine.yield('good') end)
                local bad = coroutine.create(function() error('boom') end)
                sink(coroutine.resume(good), coroutine.resume(bad))
                assert(seen[1] == true and seen[2] == false)

                local repeated = coroutine.create(function(a, b, c)
                    while true do a, b, c = coroutine.yield(a, b, c) end
                end)
                local ok1, a1, b1, c1 = coroutine.resume(repeated, 1, 2, 3)
                local ok2, a2, b2, c2 = coroutine.resume(repeated, 4, 5, 6)
                assert(ok1 and a1 == 1 and b1 == 2 and c1 == 3)
                assert(ok2 and a2 == 4 and b2 == 5 and c2 == 6)

                local function five() return 5 end
                local function pack(...) return { n = select('#', ...), ... } end
                local keyed = { value = coroutine.resume(coroutine.create(five)) }
                assert(keyed.value == true)
                local packed = pack(coroutine.resume(coroutine.create(five)))
                assert(packed.n == 2 and packed[1] == true and packed[2] == 5)
                local completed, result = coroutine.resume(coroutine.create(five))
                assert(completed == true and result == 5)

                local selfCoroutine
                selfCoroutine = coroutine.create(function()
                    local function sink(a, b) coroutine.yield('sink', a, b) end
                    local inner = coroutine.create(function() coroutine.yield(7) end)
                    sink(coroutine.resume(inner), coroutine.resume(selfCoroutine))
                    return 'done'
                end)
                local selfOk, tag, resumeOk, resumeErr = coroutine.resume(selfCoroutine)
                assert(selfOk and tag == 'sink')
                assert(resumeOk == true and resumeErr == false)

                return true
                "
            );

            await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task DirectResumeResultsSurviveSubsequentResumes(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue factory = script.Call(
                script.LoadString(
                    "return function(a, b, c) "
                        + "while true do a, b, c = coroutine.yield(a, b, c) end end"
                )
            );
            Coroutine coroutine = script.CreateCoroutineValue(factory).Coroutine;

            LuaValue first = coroutine.ResumeValues(
                LuaValue.NewNumber(1),
                LuaValue.NewNumber(2),
                LuaValue.NewNumber(3)
            );
            LuaValue second = coroutine.ResumeValues(
                LuaValue.NewNumber(4),
                LuaValue.NewNumber(5),
                LuaValue.NewNumber(6)
            );
            LuaValue third = coroutine.ResumeValues(
                LuaValue.NewNumber(7),
                LuaValue.NewNumber(8),
                LuaValue.NewNumber(9)
            );

            await Assert.That(first.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(first.Tuple.Length).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(first.Tuple[0].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(first.Tuple[1].Number).IsEqualTo(2d).ConfigureAwait(false);
            await Assert.That(first.Tuple[2].Number).IsEqualTo(3d).ConfigureAwait(false);
            await Assert.That(second.Tuple[0].Number).IsEqualTo(4d).ConfigureAwait(false);
            await Assert.That(second.Tuple[1].Number).IsEqualTo(5d).ConfigureAwait(false);
            await Assert.That(second.Tuple[2].Number).IsEqualTo(6d).ConfigureAwait(false);
            await Assert.That(third.Tuple[0].Number).IsEqualTo(7d).ConfigureAwait(false);
            await Assert.That(third.Tuple[1].Number).IsEqualTo(8d).ConfigureAwait(false);
            await Assert.That(third.Tuple[2].Number).IsEqualTo(9d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WrappedResumeResultsSurviveSubsequentResumes(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue take = script.DoString(
                @"
                local wrapped = coroutine.wrap(function(a, b, c)
                    while true do a, b, c = coroutine.yield(a, b, c) end
                end)
                local function take(n) return wrapped(n, n + 1, n + 2) end
                local a1, b1, c1 = take(1)
                local a2, b2, c2 = take(4)
                assert(a1 == 1 and b1 == 2 and c1 == 3)
                assert(a2 == 4 and b2 == 5 and c2 == 6)
                return take
                "
            );

            LuaValue first = script.Call(take, 7);
            LuaValue second = script.Call(take, 10);
            LuaValue third = script.Call(take, 13);

            await Assert.That(first.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(first.Tuple.Length).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(first.Tuple[0].Number).IsEqualTo(7d).ConfigureAwait(false);
            await Assert.That(first.Tuple[1].Number).IsEqualTo(8d).ConfigureAwait(false);
            await Assert.That(first.Tuple[2].Number).IsEqualTo(9d).ConfigureAwait(false);
            await Assert.That(second.Tuple[0].Number).IsEqualTo(10d).ConfigureAwait(false);
            await Assert.That(second.Tuple[1].Number).IsEqualTo(11d).ConfigureAwait(false);
            await Assert.That(second.Tuple[2].Number).IsEqualTo(12d).ConfigureAwait(false);
            await Assert.That(third.Tuple[0].Number).IsEqualTo(13d).ConfigureAwait(false);
            await Assert.That(third.Tuple[1].Number).IsEqualTo(14d).ConfigureAwait(false);
            await Assert.That(third.Tuple[2].Number).IsEqualTo(15d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task ReturnedResumeTupleSurvivesCloseHandlerResume(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local inner = coroutine.create(function()
                    while true do coroutine.yield(1) end
                end)
                local other = coroutine.create(function()
                    while true do coroutine.yield(2) end
                end)

                local function run()
                    local guard <close> = setmetatable({}, {
                        __close = function()
                            assert(coroutine.resume(other))
                        end,
                    })
                    return coroutine.resume(inner)
                end

                local ok, value = run()
                assert(ok and value == 1)

                local function runNamed()
                    local guard <close> = setmetatable({}, {
                        __close = function()
                            assert(coroutine.resume(other))
                        end,
                    })
                    return 'prefix', coroutine.resume(inner)
                end

                local prefix, nestedOk, nestedValue = runNamed()
                assert(prefix == 'prefix' and nestedOk and nestedValue == 1)
                return true
                "
            );

            await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task PublicScriptCallResultsSurviveSubsequentResumes(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue coroutine = script.Call(
                script.LoadString(
                    "return coroutine.create(function(a, b, c) "
                        + "while true do a, b, c = coroutine.yield(a, b, c) end end)"
                )
            );
            LuaValue resume = script.Globals.Get("coroutine").Table.Get("resume");

            LuaValue first = script.Call(
                resume,
                new[]
                {
                    coroutine,
                    LuaValue.NewNumber(1),
                    LuaValue.NewNumber(2),
                    LuaValue.NewNumber(3),
                }
            );
            LuaValue second = script.Call(
                resume,
                new[]
                {
                    coroutine,
                    LuaValue.NewNumber(4),
                    LuaValue.NewNumber(5),
                    LuaValue.NewNumber(6),
                }
            );

            await Assert.That(first.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(first.Tuple.Length).IsEqualTo(4).ConfigureAwait(false);
            await Assert.That(first.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(first.Tuple[1].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(first.Tuple[2].Number).IsEqualTo(2d).ConfigureAwait(false);
            await Assert.That(first.Tuple[3].Number).IsEqualTo(3d).ConfigureAwait(false);
            await Assert.That(second.Tuple[1].Number).IsEqualTo(4d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FailureResumeResultsSurviveSubsequentResumes(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue coroutine = script.Call(
                script.LoadString("return coroutine.create(function() error({ code = 7 }) end)")
            );
            LuaValue resume = script.Globals.Get("coroutine").Table.Get("resume");

            LuaValue first = script.Call(resume, new[] { coroutine });
            LuaValue second = script.Call(resume, new[] { coroutine });

            await Assert.That(first.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(first.Tuple[1].Type).IsEqualTo(DataType.Table).ConfigureAwait(false);
            await Assert
                .That(first.Tuple[1].Table.Get("code").Number)
                .IsEqualTo(7d)
                .ConfigureAwait(false);
            await Assert.That(second.Tuple[0].Boolean).IsFalse().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ResumeResultsSurviveSubsequentResumesInLua(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local co = coroutine.create(function(a, b, c)
                    while true do
                        a, b, c = coroutine.yield(a, b, c)
                    end
                end)
                local ok1, a1, b1, c1 = coroutine.resume(co, 1, 2, 3)
                local ok2, a2, b2, c2 = coroutine.resume(co, 4, 5, 6)
                local ok3, a3, b3, c3 = coroutine.resume(co, 7, 8, 9)
                return ok1, a1, b1, c1, ok2, a2, b2, c2, ok3, a3, b3, c3
                "
            );

            LuaValue[] values = result.Tuple;
            await Assert.That(values.Length).IsEqualTo(12).ConfigureAwait(false);
            for (int round = 0; round < 3; round++)
            {
                int offset = round * 4;
                await Assert.That(values[offset].Boolean).IsTrue().ConfigureAwait(false);
                await Assert
                    .That(values[offset + 1].Number)
                    .IsEqualTo(round * 3 + 1d)
                    .ConfigureAwait(false);
                await Assert
                    .That(values[offset + 2].Number)
                    .IsEqualTo(round * 3 + 2d)
                    .ConfigureAwait(false);
                await Assert
                    .That(values[offset + 3].Number)
                    .IsEqualTo(round * 3 + 3d)
                    .ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task PublicModuleResumeResultsSurviveSubsequentResumes(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue coroutine = script.Call(
                script.LoadString(
                    "return coroutine.create(function(a, b, c) "
                        + "while true do a, b, c = coroutine.yield(a, b, c) end end)"
                )
            );
            ScriptExecutionContext context = script.CreateDynamicExecutionContext();

            LuaValue first = CoroutineModule.Resume(
                context,
                new CallbackArgumentsView(
                    new CallbackArguments(
                        new[]
                        {
                            coroutine,
                            LuaValue.NewNumber(1),
                            LuaValue.NewNumber(2),
                            LuaValue.NewNumber(3),
                        },
                        isMethodCall: false
                    )
                )
            );
            LuaValue second = CoroutineModule.Resume(
                context,
                new CallbackArgumentsView(
                    new CallbackArguments(
                        new[]
                        {
                            coroutine,
                            LuaValue.NewNumber(4),
                            LuaValue.NewNumber(5),
                            LuaValue.NewNumber(6),
                        },
                        isMethodCall: false
                    )
                )
            );

            await Assert.That(first.Tuple[1].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(first.Tuple[2].Number).IsEqualTo(2d).ConfigureAwait(false);
            await Assert.That(first.Tuple[3].Number).IsEqualTo(3d).ConfigureAwait(false);
            await Assert.That(second.Tuple[1].Number).IsEqualTo(4d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ClrCallbackCoroutineResumeResultsAreOwned(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue proxyValue = script.Call(
                script.LoadString("return coroutine.create(coroutine.resume)")
            );
            Coroutine proxy = proxyValue.Coroutine;
            LuaValue captured = LuaValue.Nil;

            script.Globals["host_clr_resume_probe"] = LuaValue.NewCallback(
                (context, args) =>
                {
                    captured = proxy.ResumeValues(
                        context,
                        new[]
                        {
                            args[0],
                            LuaValue.NewNumber(1),
                            LuaValue.NewNumber(2),
                            LuaValue.NewNumber(3),
                        }
                    );
                    return captured;
                }
            );

            script.Call(
                script.LoadString(
                    "host_clr_resume_probe(coroutine.create(function(a, b, c) "
                        + "while true do a, b, c = coroutine.yield(a, b, c) end end))"
                )
            );

            await Assert.That(captured.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(captured.Tuple[1].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(captured.Tuple[2].Number).IsEqualTo(2d).ConfigureAwait(false);
            await Assert.That(captured.Tuple[3].Number).IsEqualTo(3d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ContextCallResultsSurviveSubsequentResumes(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue coroutine = script.Call(
                script.LoadString(
                    "return coroutine.create(function(a, b, c) "
                        + "while true do a, b, c = coroutine.yield(a, b, c) end end)"
                )
            );
            LuaValue resume = script.Globals.Get("coroutine").Table.Get("resume");
            LuaValue captured = LuaValue.Nil;

            script.Globals["host_resume_probe"] = LuaValue.NewCallback(
                (context, args) =>
                {
                    LuaValue target = args[0];
                    captured = context.Call(
                        resume,
                        target,
                        LuaValue.NewNumber(1),
                        LuaValue.NewNumber(2),
                        LuaValue.NewNumber(3)
                    );
                    return context.Call(
                        resume,
                        target,
                        LuaValue.NewNumber(4),
                        LuaValue.NewNumber(5),
                        LuaValue.NewNumber(6)
                    );
                }
            );

            script.Call(
                script.LoadString(
                    "host_resume_probe(coroutine.create(function(a, b, c) "
                        + "while true do a, b, c = coroutine.yield(a, b, c) end end))"
                )
            );

            await Assert.That(captured.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(captured.Tuple[1].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(captured.Tuple[2].Number).IsEqualTo(2d).ConfigureAwait(false);
            await Assert.That(captured.Tuple[3].Number).IsEqualTo(3d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task DirectResumeWithArgumentsAvoidsResumeTupleAllocation(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue factory = script.Call(
                script.LoadString(
                    @"
                    return function()
                        local a, b, c = 0, 0, 0
                        while true do
                            a, b, c = coroutine.yield(1)
                            if a ~= 1 or b ~= 2 or c ~= 3 then
                                error('resume arguments lost')
                            end
                        end
                    end
                    "
                )
            );
            Coroutine coroutine = script.CreateCoroutineValue(factory).Coroutine;
            coroutine.Resume();

            LuaValue first = LuaValue.NewNumber(1);
            LuaValue second = LuaValue.NewNumber(2);
            LuaValue third = LuaValue.NewNumber(3);
            for (int i = 0; i < 32; i++)
            {
                coroutine.ResumeValues(first, second, third);
            }

            const int iterations = 2048;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                coroutine.ResumeValues(first, second, third);
            }

            long bytesPerResume = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;
            await Assert
                .That(bytesPerResume)
                .IsLessThan(32L)
                .Because(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"warmed direct resume with three arguments allocated {bytesPerResume} B/op; "
                    ) + "resume arguments should borrow processor storage on the suspended path"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task SuspendedResumeReusesProcessorYieldRequest(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue chunk = script.LoadString(
                "return function() while true do coroutine.yield(42) end end"
            );
            Coroutine coroutine = script.CreateCoroutineValue(script.Call(chunk)).Coroutine;
            coroutine.Resume();

            for (int i = 0; i < 32; i++)
            {
                coroutine.ResumeValues(LuaValue.NewNumber(i));
            }

            const int iterations = 2048;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                coroutine.ResumeValues(LuaValue.NewNumber(i));
            }

            long bytesPerResume = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;

            await Assert
                .That(bytesPerResume)
                .IsLessThan(96L)
                .Because(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"warmed suspended resume allocated {bytesPerResume} B/op; "
                    )
                        + "the processor should reuse its yield request instead of allocating one per yield"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task CoroutineCreationAndResumeDispatchPreservesValues(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local function producer(n)
                    local total = 0
                    for i = 1, n do
                        total = total + i
                        coroutine.yield(total, tostring(total))
                    end
                    return total
                end

                local co = coroutine.create(function() return producer(4) end)
                local ok1, first, firstText = coroutine.resume(co)
                local ok2, second, secondText = coroutine.resume(co)
                local ok3, third, thirdText = coroutine.resume(co)
                local ok4, fourth, fourthText = coroutine.resume(co)
                local ok5, final = coroutine.resume(co)
                print(ok1, first, firstText, ok2, second, secondText, ok3, third, thirdText)
                print(ok4, fourth, fourthText, ok5, final)

                local inner = coroutine.create(function()
                    local ok, text = pcall(tostring, setmetatable({}, {
                        __tostring = function() return 'ctx' end,
                    }))
                    coroutine.yield(ok, text)
                    return 'done'
                end)
                local a, ok, text = coroutine.resume(inner)
                local b, done = coroutine.resume(inner)
                print(a, ok, text, b, done)

                assert(ok1 and firstText == '1' and ok2 and secondText == '3')
                assert(ok3 and thirdText == '6' and ok4 and fourthText == '10')
                assert(ok5 and final == 10)
                assert(a and ok and text == 'ctx' and b and done == 'done')

                return ok1, first, ok2, second, ok3, third, ok4, fourth, ok5, final,
                    ok, text, done
            "
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(13).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Number).IsEqualTo(3d).ConfigureAwait(false);
            await Assert.That(result.Tuple[4].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[5].Number).IsEqualTo(6d).ConfigureAwait(false);
            await Assert.That(result.Tuple[6].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[7].Number).IsEqualTo(10d).ConfigureAwait(false);
            await Assert.That(result.Tuple[8].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[9].Number).IsEqualTo(10d).ConfigureAwait(false);
            await Assert.That(result.Tuple[10].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[11].String).IsEqualTo("ctx").ConfigureAwait(false);
            await Assert.That(result.Tuple[12].String).IsEqualTo("done").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task CoroutineCreationDoesNotPreallocateValueStorage()
        {
            Script script = new(CoreModulePresets.Complete);
            LuaValue function = script.Call(script.LoadString("return function() return 1 end"));

            for (int i = 0; i < 16; i++)
            {
                LuaValue warm = script.CreateCoroutineValue(function);
                GC.KeepAlive(warm);
            }

            const int iterations = 256;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                LuaValue created = script.CreateCoroutineValue(function);
                GC.KeepAlive(created);
            }

            long bytesPerCoroutine = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;

            await Assert
                .That(bytesPerCoroutine)
                .IsLessThan(256L)
                .Because(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"coroutine creation allocated {bytesPerCoroutine} B/op; "
                    )
                        + "creation must only allocate the coroutine handle and defer its processor and stacks until first use"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task YieldOneArgumentAvoidsPerCallArgumentArrayAllocation()
        {
            Script script = new(CoreModulePresets.Complete);
            ScriptExecutionContext context = script.CreateDynamicExecutionContext();

            CallbackArguments noArgArguments = new(Array.Empty<LuaValue>(), isMethodCall: false);
            LuaValue[] oneArgStorage = { LuaValue.NewNumber(7) };
            CallbackArguments oneArgArguments = new(oneArgStorage, isMethodCall: false);

            MeasureYieldAllocations(context, noArgArguments, iterations: 8);
            MeasureYieldAllocations(context, oneArgArguments, iterations: 8);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            const int iterations = 1024;
            long noArgAllocated = MeasureYieldAllocations(context, noArgArguments, iterations);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            long oneArgAllocated = MeasureYieldAllocations(context, oneArgArguments, iterations);

            long extraBytesPerYield = (oneArgAllocated - noArgAllocated) / iterations;

            await Assert.That(extraBytesPerYield).IsLessThan(16).ConfigureAwait(false);

            LuaValue result = CoroutineModule.Yield(
                context,
                new CallbackArgumentsView(oneArgArguments)
            );
            ReadOnlyMemory<LuaValue> values = result.YieldRequest.ReturnValues;
            await Assert.That(values.Length).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(values.Span[0].Number).IsEqualTo(7d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task YieldRequestToTuplePreservesZeroYieldEmptyTuple()
        {
            Script script = new(CoreModulePresets.Complete);
            ScriptExecutionContext context = script.CreateDynamicExecutionContext();
            CallbackArguments arguments = new(Array.Empty<LuaValue>(), isMethodCall: false);

            LuaValue directResult = CoroutineModule.Yield(
                context,
                new CallbackArgumentsView(arguments)
            );
            LuaValue directTuple = directResult.YieldRequest.ToTuple();

            await Assert
                .That(directTuple.Tuple)
                .IsSameReferenceAs(LuaValue.EmptyTuple.Tuple)
                .ConfigureAwait(false);

            LuaValue materializedResult = CoroutineModule.Yield(
                context,
                new CallbackArgumentsView(arguments)
            );
            ReadOnlyMemory<LuaValue> values = materializedResult.YieldRequest.ReturnValues;
            LuaValue materializedTuple = materializedResult.YieldRequest.ToTuple();

            await Assert.That(values.Length).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(materializedTuple.Tuple)
                .IsSameReferenceAs(LuaValue.EmptyTuple.Tuple)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task YieldRequestToTupleReusesFixedArityReturnValuesBuffer()
        {
            Script script = new(CoreModulePresets.Complete);
            ScriptExecutionContext context = script.CreateDynamicExecutionContext();
            CallbackArguments arguments = new(
                new[] { LuaValue.NewString("alpha"), LuaValue.NewNumber(2) },
                isMethodCall: false
            );

            LuaValue result = CoroutineModule.Yield(context, new CallbackArgumentsView(arguments));
            LuaValue tuple = result.YieldRequest.ToTuple();
            ReadOnlyMemory<LuaValue> values = result.YieldRequest.ReturnValues;

            bool hasArray = MemoryMarshal.TryGetArray(values, out ArraySegment<LuaValue> segment);

            await Assert.That(tuple.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(tuple.Tuple.Length).IsEqualTo(2).ConfigureAwait(false);
            await Assert.That(values.Length).IsEqualTo(2).ConfigureAwait(false);
            await Assert.That(hasArray).IsTrue().ConfigureAwait(false);
            await Assert.That(segment.Offset).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(segment.Count).IsEqualTo(2).ConfigureAwait(false);
            await Assert.That(segment.Array).IsSameReferenceAs(tuple.Tuple).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task YieldRequestNormalizesNullArrayReturnValuesToNil()
        {
            LuaValue[] originalValues =
            {
                LuaValue.NewString("head"),
                default,
                LuaValue.NewString("tail"),
            };
            LuaValue result = LuaValue.NewYieldReq(originalValues);

            ReadOnlyMemory<LuaValue> values = result.YieldRequest.ReturnValues;
            LuaValue tuple = result.YieldRequest.ToTuple();

            await Assert.That(originalValues[1].Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
            await Assert.That(values.Length).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(values.Span[0].String).IsEqualTo("head").ConfigureAwait(false);
            await Assert.That(values.Span[1].Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
            await Assert.That(values.Span[2].String).IsEqualTo("tail").ConfigureAwait(false);
            await Assert.That(tuple.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(tuple.Tuple[1].Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task YieldRequestNormalizesSingleFixedNullReturnValueToNil()
        {
            LuaValue result = LuaValue.NewYieldReq(default(LuaValue));

            LuaValue tuple = result.YieldRequest.ToTuple();
            ReadOnlyMemory<LuaValue> values = result.YieldRequest.ReturnValues;

            await Assert.That(tuple.Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
            await Assert.That(values.Length).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(values.Span[0].Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task YieldRequestNormalizesFixedNullReturnValuesToNil()
        {
            LuaValue result = LuaValue.NewYieldReq(
                LuaValue.NewString("head"),
                default(LuaValue),
                LuaValue.NewString("tail")
            );

            ReadOnlyMemory<LuaValue> values = result.YieldRequest.ReturnValues;
            LuaValue tuple = result.YieldRequest.ToTuple();

            await Assert.That(values.Length).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(values.Span[1].Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
            await Assert.That(tuple.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(tuple.Tuple[1].Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task YieldReturnsYieldRequestWithArguments(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue yieldFunc = script.Globals.Get("coroutine").Table.Get("yield");

            LuaValue result = script.Call(
                yieldFunc,
                LuaValue.NewNumber(7),
                LuaValue.NewString("value")
            );

            await Assert.That(result.Type).IsEqualTo(DataType.YieldRequest).ConfigureAwait(false);
            await Assert.That(result.YieldRequest.Forced).IsFalse().ConfigureAwait(false);

            ReadOnlyMemory<LuaValue> values = result.YieldRequest.ReturnValues;
            await Assert.That(values.Length).IsEqualTo(2).ConfigureAwait(false);
            await Assert.That(values.Span[0].Number).IsEqualTo(7d).ConfigureAwait(false);
            await Assert.That(values.Span[1].String).IsEqualTo("value").ConfigureAwait(false);
        }

        private static long MeasureYieldAllocations(
            ScriptExecutionContext context,
            CallbackArguments arguments,
            int iterations
        )
        {
            long before = GC.GetAllocatedBytesForCurrentThread();

            for (int i = 0; i < iterations; i++)
            {
                LuaValue result = CoroutineModule.Yield(
                    context,
                    new CallbackArgumentsView(arguments)
                );
                if (result.Type != DataType.YieldRequest || result.YieldRequest.Forced)
                {
                    throw new ScriptRuntimeException("coroutine.yield allocation probe failed");
                }
            }

            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        // =====================================================
        // coroutine.running() Version Parity Tests (Additional)
        // These are duplicate/supplemental tests that already exist above
        // =====================================================
        // Lua 5.1: coroutine.running() returns only the coroutine
        // Lua 5.2+: coroutine.running() returns (coroutine, isMain)

        /// <summary>
        /// Verifies that Lua 5.1 mode returns only the coroutine from coroutine.running().
        /// </summary>
        [global::TUnit.Core.Test]
        [Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task RunningReturnsOnlyCoroutineInLua51(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                -- Count how many values coroutine.running returns
                local function countReturns()
                    return select('#', coroutine.running())
                end
                
                local co = coroutine.create(countReturns)
                local ok, count = coroutine.resume(co)
                return count
                "
            );

            // In Lua 5.1, coroutine.running() returns only 1 value
            await Assert.That(result.Number).IsEqualTo(1).ConfigureAwait(false);
        }

        /// <summary>
        /// Verifies that Lua 5.2+ mode returns (coroutine, isMain) from coroutine.running().
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task RunningReturnsTupleInLua52Plus(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                -- Count how many values coroutine.running returns
                local function countReturns()
                    return select('#', coroutine.running())
                end
                
                local co = coroutine.create(countReturns)
                local ok, count = coroutine.resume(co)
                return count
                "
            );

            // In Lua 5.2+, coroutine.running() returns 2 values
            await Assert.That(result.Number).IsEqualTo(2).ConfigureAwait(false);
        }

        /// <summary>
        /// Verifies that Lua 5.1 mode's coroutine.running() returns the correct coroutine.
        /// </summary>
        [global::TUnit.Core.Test]
        [Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task RunningReturnsCorrectCoroutineInLua51(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local function checkRunning()
                    local running = coroutine.running()
                    -- Should be a thread value, not nil
                    return type(running)
                end
                
                local co = coroutine.create(checkRunning)
                local ok, result = coroutine.resume(co)
                return result
                "
            );

            await Assert.That(result.String).IsEqualTo("thread").ConfigureAwait(false);
        }

        /// <summary>
        /// Verifies that Lua 5.2+ mode's coroutine.running() returns isMain=false inside a coroutine.
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task RunningReturnsIsMainFalseInsideCoroutineInLua52Plus(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local function checkIsMain()
                    local _, isMain = coroutine.running()
                    return isMain
                end
                
                local co = coroutine.create(checkIsMain)
                local ok, isMain = coroutine.resume(co)
                return isMain
                "
            );

            await Assert.That(result.Boolean).IsFalse().ConfigureAwait(false);
        }

        /// <summary>
        /// Verifies that Lua 5.2+ mode's coroutine.running() returns isMain=true in the main thread.
        /// </summary>
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task RunningReturnsIsMainTrueInMainThreadInLua52Plus(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);

            LuaValue result = script.DoString(
                @"
                local _, isMain = coroutine.running()
                return isMain
                "
            );

            await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
        }

        private static bool UsesNoErrorObjectMarker(LuaCompatibilityVersion version)
        {
            return LuaVersionDefaults.Resolve(version) >= LuaCompatibilityVersion.Lua55;
        }

        private static Script CreateScript()
        {
            return new Script(CoreModulePresets.Complete);
        }
    }
}
