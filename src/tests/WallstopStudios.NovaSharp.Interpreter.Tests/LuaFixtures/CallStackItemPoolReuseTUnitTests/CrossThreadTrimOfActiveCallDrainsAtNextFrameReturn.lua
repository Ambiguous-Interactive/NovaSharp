-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:330
-- @test: CallStackItemPoolReuseTUnitTests.CrossThreadTrimOfActiveCallDrainsAtNextFrameReturn
local trimFromAnotherThread = trimFromAnotherThread or function() end
                local probe = probe or function() end
                local function recurse(n)
                    if n == 0 then return 0 end
                    local value = recurse(n - 1)
                    if n == 32 then trimFromAnotherThread() end
                    if n == 40 then probe() end
                    return value + 1
                end
                return recurse(64)
