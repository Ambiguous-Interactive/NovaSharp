-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/NonTailCallFastPathTUnitTests.cs:25
-- @test: NonTailCallFastPathTUnitTests.NonTailCallsPreserveArgumentsResultsAndFallbacks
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
