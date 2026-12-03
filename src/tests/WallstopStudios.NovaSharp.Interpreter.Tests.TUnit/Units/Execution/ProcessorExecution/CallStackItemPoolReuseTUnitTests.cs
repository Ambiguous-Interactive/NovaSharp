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
    /// Guards the pooled call-frame lifecycle: repeated calls must not leak local scopes or
    /// captured upvalues between frames.
    /// </summary>
    public sealed class CallStackItemPoolReuseTUnitTests
    {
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
    }
}
