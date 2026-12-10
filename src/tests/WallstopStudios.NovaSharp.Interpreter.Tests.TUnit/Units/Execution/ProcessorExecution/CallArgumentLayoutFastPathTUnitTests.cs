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
    /// Guards the marker-free call argument layout for fixed arguments, varargs, tuple returns,
    /// and tail-call frame reuse.
    /// </summary>
    internal sealed class CallArgumentLayoutFastPathTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FixedVarargAndTailCallLayoutsRemainCorrect(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local function pack(a, b, ...)
                    return a + b, select('#', ...), ...
                end

                local function tail(n, acc)
                    if n == 0 then
                        return acc
                    end
                    return tail(n - 1, acc + n)
                end

                local function run(x)
                    local sum, count, first, second = pack(x, 2, 3, 4)
                    local total = tail(5, 0)
                    return sum, count, first, second, total
                end

                return run(1)
                "
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(5).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Number).IsEqualTo(3d).ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(2d).ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Number).IsEqualTo(3d).ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Number).IsEqualTo(4d).ConfigureAwait(false);
            await Assert.That(result.Tuple[4].Number).IsEqualTo(15d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FixedAndVarargParametersBindLeadingArguments(
            LuaCompatibilityVersion version
        )
        {
            const string expected =
                "1:2:nil\n4:5:6\n1:2:3\nnil:nil:nil\n5\nnil\nnil\n7:8:9\nx:7:2\nx:nil:0\nnil:nil:nil\nx:nil:0\nx:7:1";
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"local function three(a, b, c)
                    return tostring(a) .. ':' .. tostring(b) .. ':' .. tostring(c)
                end

                local function vararg(a, b, ...)
                    return tostring(a) .. ':' .. tostring(b) .. ':' .. select('#', ...)
                end

                local function one(a)
                    return tostring(a)
                end

                local function tail()
                    return 7, 8, 9
                end

                local function none()
                end

                local lines = {
                    three(1, 2),
                    three(4, 5, 6),
                    three(1, 2, 3, 4),
                    three(),
                    one(5),
                    one(nil),
                    one(),
                    three(tail()),
                    vararg('x', tail()),
                    vararg('x'),
                    three(none()),
                    vararg('x', none()),
                    vararg('x', 7, 8),
                }

                local joined = table.concat(lines, '\n')
                print(joined)
                return joined"
            );

            await Assert.That(result.String).IsEqualTo(expected).ConfigureAwait(false);
        }
    }
}
