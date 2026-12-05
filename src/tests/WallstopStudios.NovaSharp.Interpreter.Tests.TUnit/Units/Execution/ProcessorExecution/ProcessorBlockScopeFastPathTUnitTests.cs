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
    /// Guards the ordinary block-scope fast path: nested blocks without to-be-closed locals must
    /// neither retain pooled close state nor disturb an enclosing block that does have closers.
    /// </summary>
    internal sealed class ProcessorBlockScopeFastPathTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task NestedBlocksKeepPerCallLocalStateIsolated(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local function run(base)
                    local total = base
                    do
                        local shadow = 1
                        total = total + shadow
                        for i = 1, 3 do
                            local inner = shadow + i
                            total = total + inner
                        end
                    end

                    if total > 0 then
                        local branch = 10
                        total = total + branch
                    else
                        local branch = 20
                        total = total + branch
                    end

                    while total > 100 do
                        local over = total - 100
                        total = total - over
                    end

                    return total
                end

                local first, second, third = run(0), run(5), run(0)
                assert(first == 20 and second == 25 and third == 20, 'nested block totals')
                return first, second, third
                "
            );

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple).ConfigureAwait(false);
            await Assert.That(result.Tuple.Length).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].Number).IsEqualTo(20d).ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(25d).ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Number).IsEqualTo(20d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task NestedBlocksWithoutClosersPreserveEnclosingCloseScope(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
                local log = {}
                local function mark(name)
                    log[#log + 1] = name
                end

                local function closer(name)
                    return setmetatable({}, {
                        __close = function()
                            mark(name)
                        end
                    })
                end

                local function run()
                    local outer <close> = closer('outer')
                    do
                        local inner = 1
                        mark('inner:' .. inner)
                    end

                    for i = 1, 2 do
                        local loop = i
                        mark('loop:' .. loop)
                    end

                    mark('after')
                end

                run()
                local actual = table.concat(log, ',')
                assert(actual == 'inner:1,loop:1,loop:2,after,outer', 'close order: ' .. actual)
                return actual
                "
            );

            await Assert
                .That(result.String)
                .IsEqualTo("inner:1,loop:1,loop:2,after,outer")
                .ConfigureAwait(false);
        }
    }
}
