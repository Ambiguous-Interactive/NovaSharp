-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallArgumentLayoutFastPathTUnitTests.cs:23
-- @test: CallArgumentLayoutFastPathTUnitTests.FixedVarargAndTailCallLayoutsRemainCorrect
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
