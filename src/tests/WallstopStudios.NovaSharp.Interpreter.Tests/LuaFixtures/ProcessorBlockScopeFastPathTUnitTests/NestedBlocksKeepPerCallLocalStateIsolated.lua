-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/ProcessorBlockScopeFastPathTUnitTests.cs:23
-- @test: ProcessorBlockScopeFastPathTUnitTests.NestedBlocksKeepPerCallLocalStateIsolated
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
