-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:205
-- @test: CallStackItemPoolReuseTUnitTests.RetainedScopeResetSurvivesRecursiveReuse
local function sixteen(x)
                    local a1, a2, a3, a4 = x + 1, x + 2, x + 3, x + 4
                    local b1, b2, b3, b4 = x + 5, x + 6, x + 7, x + 8
                    local c1, c2, c3, c4 = x + 9, x + 10, x + 11, x + 12
                    local d1, d2, d3, d4 = x + 13, x + 14, x + 15, x + 16
                    local function sum()
                        return a1 + a2 + a3 + a4
                            + b1 + b2 + b3 + b4
                            + c1 + c2 + c3 + c4
                            + d1 + d2 + d3 + d4
                    end
                    if x > 0 then
                        return sum() + sixteen(x - 1)
                    end
                    return sum()
                end

                local function tail(n, acc)
                    if n == 0 then
                        return acc
                    end
                    return tail(n - 1, acc + n)
                end

                local total = 0
                for _ = 1, 20 do
                    total = total + sixteen(8)
                end
                total = total + tail(10, 0)
                assert(total == 36055, 'retained scope total: ' .. tostring(total))
                return total
