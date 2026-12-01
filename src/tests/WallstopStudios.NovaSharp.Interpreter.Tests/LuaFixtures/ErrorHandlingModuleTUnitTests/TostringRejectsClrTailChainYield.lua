-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:823
-- @test: ErrorHandlingModuleTUnitTests.TostringRejectsClrTailChainYield
yieldingTail = function() coroutine.yield('pause') end
                local value = setmetatable({}, { __tostring = clrTostring })
                local task = coroutine.create(function() return tostring(value) end)
                local resumed, failure = coroutine.resume(task)
                print(resumed, type(failure))
                return resumed, failure
