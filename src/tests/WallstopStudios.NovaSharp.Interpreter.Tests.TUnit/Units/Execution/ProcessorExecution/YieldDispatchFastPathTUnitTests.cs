namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution.ProcessorExecution
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Exercises coroutine yield boundaries as the VM dispatches calls, loop jumps, and returns.
    /// </summary>
    internal sealed class YieldDispatchFastPathTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task YieldBoundariesAcrossCallsLoopsAndReturns(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local function worker(n)
                    local total = 0
                    for i = 1, n do
                        total = total + i
                        coroutine.yield(total)
                    end
                    return total, n
                end

                local co = coroutine.create(function() return worker(3) end)
                local values = {}
                while true do
                    local ok, first, second = coroutine.resume(co)
                    assert(ok, first)
                    if coroutine.status(co) == 'dead' then
                        values[#values + 1] = first
                        values[#values + 1] = second
                        break
                    end
                    values[#values + 1] = first
                end

                local actual = table.concat(values, ',')
                assert(actual == '1,3,6,6,3', actual)
                return actual
                "
            );

            await Assert.That(result.String).IsEqualTo("1,3,6,6,3").ConfigureAwait(false);
        }
    }
}
