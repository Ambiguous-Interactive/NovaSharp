namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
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
    }
}
