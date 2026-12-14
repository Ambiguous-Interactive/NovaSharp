namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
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
    }
}
