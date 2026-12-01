-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1127
-- @test: ErrorHandlingModuleTUnitTests.TostringRejectsMetamethodYield
local value = setmetatable({}, { __tostring = function()
                    coroutine.yield('pause')
                    return 'ok'
                end })
                local task = coroutine.create(function() return tostring(value) end)
                local resumed, failure = coroutine.resume(task)
                print(resumed, type(failure))
                return resumed, failure
