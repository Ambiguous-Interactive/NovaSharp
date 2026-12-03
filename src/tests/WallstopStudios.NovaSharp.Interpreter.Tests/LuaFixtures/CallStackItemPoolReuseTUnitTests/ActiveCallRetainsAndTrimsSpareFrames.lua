-- @lua-versions: 5.1+
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:124
-- @test: CallStackItemPoolReuseTUnitTests.ActiveCallRetainsAndTrimsSpareFrames
local function recurse(n)
                    if n == 0 then return 0 end
                    local value = recurse(n - 1)
                    if n == 32 then probe() end
                    return value + 1
                end
                return recurse(64)
