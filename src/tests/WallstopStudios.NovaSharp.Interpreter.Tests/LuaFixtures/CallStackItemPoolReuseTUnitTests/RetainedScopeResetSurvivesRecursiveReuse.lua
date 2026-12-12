-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:234
-- @test: CallStackItemPoolReuseTUnitTests.RetainedScopeResetSurvivesRecursiveReuse
local function fourteen(x)
                    local a1, a2, a3, a4 = x + 1, x + 2, x + 3, x + 4
                    local a5, a6, a7, a8 = x + 5, x + 6, x + 7, x + 8
                    local a9, a10, a11, a12 = x + 9, x + 10, x + 11, x + 12
                    local total = a1 + a2 + a3 + a4 + a5 + a6 + a7 + a8 + a9 + a10 + a11 + a12
                    if x > 0 then
                        return total + fourteen(x - 1)
                    end
                    return total
                end

                local function tail(n, acc)
                    if n == 0 then
                        return acc
                    end
                    return tail(n - 1, acc + n)
                end

                local total = 0
                for _ = 1, 20 do
                    total = total + fourteen(8)
                end
                total = total + tail(10, 0)
                assert(total == 22735, 'retained scope total: ' .. tostring(total))
                return total
