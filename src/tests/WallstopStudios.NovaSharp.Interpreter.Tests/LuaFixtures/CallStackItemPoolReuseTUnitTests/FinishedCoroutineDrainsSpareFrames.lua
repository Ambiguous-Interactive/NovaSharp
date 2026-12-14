-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:468
-- @test: CallStackItemPoolReuseTUnitTests.FinishedCoroutineDrainsSpareFrames
local function inner(value)
                    local doubled = value * 2
                    return doubled
                end
                function replacement()
                    return 1
                end
                normal_co = coroutine.create(function()
                    local result = inner(21)
                    return result
                end)
                failing_co = coroutine.create(function()
                    local result = inner(21)
                    error('expected failure', 0)
                end)
                suspended_co = coroutine.create(function()
                    local result = inner(21)
                    coroutine.yield(result)
                    return 0
                end)
                local ok1, r1 = coroutine.resume(normal_co)
                assert(ok1 and r1 == 42)
                local ok2, e2 = coroutine.resume(failing_co)
                assert(not ok2 and tostring(e2):find('expected failure', 1, true))
                local ok3, r3 = coroutine.resume(suspended_co)
                assert(ok3 and r3 == 42)
                return 1
