namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Interop;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Pins the deferred value-stack clear contract: call returns leave their temporaries above
    /// the stack head until an execution boundary releases them.
    /// </summary>
    internal sealed class DeferredValueStackClearTUnitTests
    {
        [Test]
        [AllLuaVersions]
        public async Task TopLevelExecutionClearsDeadValueStackSlots(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Processor processor = script.GetMainProcessorForTests();

            LuaValue result = script.DoString(
                @"local function make(value)
    return value
end

local function walk(n)
    if n == 0 then
        make({ 1, 2, 3 })
        return 'leaf'
    end

    return walk(n - 1) .. 'x'
end

local last = walk(4)
print(last)
return last"
            );

            await Assert.That(result.String).IsEqualTo("leafxxxx").ConfigureAwait(false);

            FastStack<LuaValue> valueStack = processor.GetValueStackForTests();
            await Assert.That(valueStack.Count).IsEqualTo(0).ConfigureAwait(false);
            for (int i = 0; i < valueStack.Capacity; i++)
            {
                await Assert.That(valueStack[i].IsNil).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task SuspendedCoroutineClearsDeadValueStackSlots(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Coroutine coroutine = script
                .CreateCoroutineValue(
                    script.LoadString(
                        @"local function make(value)
    return value
end

local function worker()
    make({ 1, 2, 3 })
    coroutine.yield('paused')
    return 'done'
end

return worker()"
                    )
                )
                .Coroutine;

            LuaValue result = coroutine.Resume();

            await Assert.That(result.String).IsEqualTo("paused").ConfigureAwait(false);

            FastStack<LuaValue> valueStack = coroutine
                .GetProcessorForTests()
                .GetValueStackForTests();
            await Assert
                .That(valueStack.DeferredClearTopForTests)
                .IsEqualTo(valueStack.Count)
                .ConfigureAwait(false);
            for (int i = valueStack.Count; i < valueStack.Capacity; i++)
            {
                await Assert.That(valueStack[i].IsNil).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task ErrorDeathCoroutineClearsDeadValueStackSlots(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Coroutine coroutine = script
                .CreateCoroutineValue(
                    script.LoadString(
                        @"local function make(value)
    return value
end

local function boom(n)
    if n == 0 then
        make({ 1, 2, 3 })
        error('boom')
    end

    return boom(n - 1) .. 'x'
end

return boom(6)"
                    )
                )
                .Coroutine;

            _ = Assert.Throws<ScriptRuntimeException>(() => coroutine.Resume());
            await Assert.That(coroutine.State).IsEqualTo(CoroutineState.Dead).ConfigureAwait(false);

            FastStack<LuaValue> valueStack = coroutine
                .GetProcessorForTests()
                .GetValueStackForTests();
            await Assert
                .That(valueStack.DeferredClearTopForTests)
                .IsEqualTo(valueStack.Count)
                .ConfigureAwait(false);
            for (int i = valueStack.Count; i < valueStack.Capacity; i++)
            {
                await Assert.That(valueStack[i].IsNil).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [NotInParallel]
        [AllLuaVersions]
        public async Task HostCallbackReleasesDeferredValueStackSlots(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            List<string> output = new();
            script.Options.DebugPrint = output.Add;
            WeakReference weakValue = null;
            script.Globals["host_create"] = LuaValue.NewCallback(
                (_, _) =>
                {
                    LuaValue created = CreateTrackedTable(script, out WeakReference weak);
                    weakValue = weak;
                    return created;
                }
            );
            script.Globals["host_check"] = LuaValue.NewCallback(
                (_, _) => CheckCollected(weakValue)
            );
            script.Globals["host_view_check"] = LuaValue.NewCallbackView(
                script,
                (in ScriptExecutionContext _, in CallbackArgumentsView _) =>
                    CheckCollected(weakValue)
            );
            script.Globals["host_nocontext_check"] = LuaValue.NewCallbackView(
                script,
                (in CallbackArgumentsView _) => CheckCollected(weakValue)
            );
            script.Globals["host_call_lua"] = LuaValue.NewCallback(
                (ScriptExecutionContext context, CallbackArguments args) =>
                {
                    context.Call(args[0]);
                    return CheckCollected(weakValue);
                }
            );
            script.Globals["probe"] = UserData.Create(
                script,
                new object(),
                new CheckOnIndexDescriptor(() => CheckCollected(weakValue))
            );

            // Warm the callback dispatch paths before probing: a stale return buffer in
            // optimized code previously only surfaced after other tests warmed the shared
            // callback helpers.
            script.Globals["warm_legacy"] = LuaValue.NewCallback((_, _) => LuaValue.Nil);
            script.Globals["warm_view"] = LuaValue.NewCallbackView(
                script,
                (in CallbackArgumentsView _) => LuaValue.Nil
            );

            LuaValue result = LuaFixtureHelper
                .ForCallingTest<DeferredValueStackClearTUnitTests>()
                .RunFixture(script);

            string observedOutput = string.Join("\n", output);
            await Assert
                .That(observedOutput)
                .IsEqualTo(
                    "true\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue\ttrue"
                )
                .ConfigureAwait(false);
            await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
        }

        private sealed class CheckOnIndexDescriptor : IUserDataDescriptor
        {
            private readonly Func<LuaValue> _check;

            internal CheckOnIndexDescriptor(Func<LuaValue> check)
            {
                _check = check;
            }

            public string Name => "probe";

            public Type Type => typeof(object);

            public bool TryIndex(
                Script script,
                object obj,
                LuaValue index,
                bool isDirectIndexing,
                out LuaValue value
            )
            {
                value = _check();
                return true;
            }

            public bool SetIndex(
                Script script,
                object obj,
                LuaValue index,
                LuaValue value,
                bool isDirectIndexing
            )
            {
                return false;
            }

            public string AsString(object obj)
            {
                return obj != null ? obj.ToString() : null;
            }

            public bool TryMetaIndex(Script script, object obj, string metaname, out LuaValue value)
            {
                value = LuaValue.Nil;
                return false;
            }

            public bool IsTypeCompatible(Type type, object obj)
            {
                return type != null && type.IsInstanceOfType(obj);
            }
        }

        [Test]
        public async Task ScriptReleaseSkipsProcessorOwnedByAnotherThread()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            Processor processor = script.GetMainProcessorForTests();
            FastStack<LuaValue> stack = processor.GetValueStackForTests();
            stack.Push(LuaValue.FromString("retained"));
            stack.CropAtCount(0);

            using (DeferredActionScope.Run(() => processor.SetThreadOwnershipStateForTests(-1, 0)))
            {
                script.ReleaseDeferredValueStackSlots();
                await Assert
                    .That(stack.DeferredClearTopForTests)
                    .IsEqualTo(1)
                    .ConfigureAwait(false);
                await Assert.That(stack[0].IsNil).IsFalse().ConfigureAwait(false);

                processor.SetThreadOwnershipStateForTests(
                    Environment.CurrentManagedThreadId + 1,
                    1
                );
                script.ReleaseDeferredValueStackSlots();
                await Assert
                    .That(stack.DeferredClearTopForTests)
                    .IsEqualTo(1)
                    .ConfigureAwait(false);
                await Assert.That(stack[0].IsNil).IsFalse().ConfigureAwait(false);

                processor.SetThreadOwnershipStateForTests(Environment.CurrentManagedThreadId, 1);
                script.ReleaseDeferredValueStackSlots();
                await Assert
                    .That(stack.DeferredClearTopForTests)
                    .IsEqualTo(0)
                    .ConfigureAwait(false);
                await Assert.That(stack[0].IsNil).IsTrue().ConfigureAwait(false);
            }
        }

        private static LuaValue CheckCollected(WeakReference weakValue)
        {
            for (int attempt = 0; attempt < 3 && weakValue != null && weakValue.IsAlive; attempt++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }

            return LuaValue.FromBoolean(weakValue != null && !weakValue.IsAlive);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static LuaValue CreateTrackedTable(Script script, out WeakReference weak)
        {
            Table table = new(script);
            weak = new WeakReference(table);
            return LuaValue.NewTable(table);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task FailedCoroutineCloseClearsDeadValueStackSlots(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            script.Globals.Set(
                "boom",
                LuaValue.NewCallback(script, (context, args) =>
                    throw new InvalidOperationException("close boom")
                )
            );
            Coroutine coroutine = script
                .CreateCoroutineValue(
                    script.LoadString(
                        @"local closed <close> = setmetatable({}, {
    __close = function()
        boom()
    end,
})

coroutine.yield('paused')
return 'done'"
                    )
                )
                .Coroutine;

            LuaValue result = coroutine.Resume();
            await Assert.That(result.String).IsEqualTo("paused").ConfigureAwait(false);

            _ = Assert.Throws<InvalidOperationException>(() => coroutine.Close());

            FastStack<LuaValue> valueStack = coroutine
                .GetProcessorForTests()
                .GetValueStackForTests();
            await Assert
                .That(valueStack.DeferredClearTopForTests)
                .IsEqualTo(valueStack.Count)
                .ConfigureAwait(false);
            for (int i = valueStack.Count; i < valueStack.Capacity; i++)
            {
                await Assert.That(valueStack[i].IsNil).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [NotInParallel]
        [AllLuaVersions]
        public async Task HostCallbackReleasesNamedIndexCacheReferences(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            WeakReference weakValue = null;
            WeakReference weakField = null;
            script.Globals["host_create"] = LuaValue.NewCallback(
                (_, _) =>
                {
                    LuaValue created = CreateTrackedTableWithValue(
                        script,
                        out WeakReference tableWeak,
                        out WeakReference fieldWeak
                    );
                    weakValue = tableWeak;
                    weakField = fieldWeak;
                    return created;
                }
            );
            script.Globals["host_check"] = LuaValue.NewCallback(
                (_, _) =>
                    LuaValue.FromBoolean(
                        CheckCollected(weakValue).Boolean && CheckCollected(weakField).Boolean
                    )
            );

            LuaValue result = LuaFixtureHelper
                .ForCallingTest<DeferredValueStackClearTUnitTests>()
                .RunFixture(script);

            await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static LuaValue CreateTrackedTableWithValue(
            Script script,
            out WeakReference weakTable,
            out WeakReference weakField
        )
        {
            Table field = new(script);
            field.Set("data", LuaValue.FromBoolean(true));
            Table table = new(script);
            table.Set("value", LuaValue.NewTable(field));
            weakTable = new WeakReference(table);
            weakField = new WeakReference(field);
            return LuaValue.NewTable(table);
        }
    }
}
