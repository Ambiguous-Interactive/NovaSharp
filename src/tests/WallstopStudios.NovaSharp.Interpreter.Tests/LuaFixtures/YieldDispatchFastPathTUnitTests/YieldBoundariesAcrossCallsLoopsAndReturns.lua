-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/YieldDispatchFastPathTUnitTests.cs:22
-- @test: YieldDispatchFastPathTUnitTests.YieldBoundariesAcrossCallsLoopsAndReturns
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
