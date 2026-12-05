-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:366
-- @test: CallStackItemPoolReuseTUnitTests.CrossThreadTrimDrainsSuspendedCoroutineImmediately
local function burn(n)
                    if n == 0 then return 0 end
                    return burn(n - 1) + 1
                end
                local co = coroutine.create(function()
                    burn(16)
                    coroutine.yield()
                    return burn(4)
                end)
                assert(coroutine.resume(co))
                return co
