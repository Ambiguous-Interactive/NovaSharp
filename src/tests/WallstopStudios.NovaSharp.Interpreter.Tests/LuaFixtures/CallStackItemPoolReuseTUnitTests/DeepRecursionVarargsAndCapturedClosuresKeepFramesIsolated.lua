-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:65
-- @test: CallStackItemPoolReuseTUnitTests.DeepRecursionVarargsAndCapturedClosuresKeepFramesIsolated
local function descend(depth, ...)
                    local count = select('#', ...)
                    local first = ...
                    local offset = depth
                    if depth == 0 then
                        return function() return count, (first or 0) + offset end
                    end
                    return descend(depth - 1, depth, first)
                end

                local total, sum = 0, 0
                for i = 1, 50 do
                    local f = descend(20, i)
                    local count, value = f()
                    total = total + count
                    sum = sum + value
                end

                return total, sum
