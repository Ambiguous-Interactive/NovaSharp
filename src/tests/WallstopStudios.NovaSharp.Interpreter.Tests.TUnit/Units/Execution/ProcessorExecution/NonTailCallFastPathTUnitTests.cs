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
    /// Exercises the ordinary non-tail Lua call path, including multi-value arguments,
    /// callable-table fallback, CLR callback fallback, and nested Lua calls.
    /// </summary>
    internal sealed class NonTailCallFastPathTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task NonTailCallsPreserveArgumentsResultsAndFallbacks(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local function collect(...)
                    local count = select('#', ...)
                    local total = 0
                    for i = 1, count do
                        total = total + select(i, ...)
                    end
                    return total, count
                end

                local function run(n)
                    local total, count = collect(n, n + 1, n + 2)
                    local callable = setmetatable({}, {
                        __call = function(_, value)
                            return value * 2
                        end
                    })
                    local doubled = callable(21)
                    local upper = string.upper('ok')
                    local nested = (function(value) return value + 1 end)(total)
                    return total, count, doubled, upper, nested
                end

                return run(10)
                "
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(5).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Number).IsEqualTo(33d).ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(3d).ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Number).IsEqualTo(42d).ConfigureAwait(false);
            await Assert.That(result.Tuple[3].String).IsEqualTo("OK").ConfigureAwait(false);
            await Assert.That(result.Tuple[4].Number).IsEqualTo(34d).ConfigureAwait(false);
        }
    }
}
