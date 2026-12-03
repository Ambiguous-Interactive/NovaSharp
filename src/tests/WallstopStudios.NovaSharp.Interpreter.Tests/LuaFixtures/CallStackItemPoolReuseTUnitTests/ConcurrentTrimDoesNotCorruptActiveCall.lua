-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:191
-- @test: CallStackItemPoolReuseTUnitTests.ConcurrentTrimDoesNotCorruptActiveCall
local startTrimmer = startTrimmer or function() end
                local function touch(n)
                    if n == 0 then return 0 end
                    return touch(n - 1)
                end
                local function recurse(n)
                    if n == 0 then return 0 end
                    local value = recurse(n - 1)
                    if n == 128 then
                        startTrimmer()
                        touch(32)
                    end
                    return value + 1
                end
                return recurse(256)
