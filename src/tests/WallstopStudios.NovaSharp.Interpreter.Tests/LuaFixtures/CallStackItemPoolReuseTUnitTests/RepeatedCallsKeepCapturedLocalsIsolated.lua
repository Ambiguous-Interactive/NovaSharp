-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:23
-- @test: CallStackItemPoolReuseTUnitTests.RepeatedCallsKeepCapturedLocalsIsolated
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
