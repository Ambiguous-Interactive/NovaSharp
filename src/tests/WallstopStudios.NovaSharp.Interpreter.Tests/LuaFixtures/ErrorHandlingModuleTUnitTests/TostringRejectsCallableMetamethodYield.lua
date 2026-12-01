-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1150
-- @test: ErrorHandlingModuleTUnitTests.TostringRejectsCallableMetamethodYield
local callable = setmetatable({}, { __call = function(self)
                    coroutine.yield('pause')
                    return 'ok'
                end })
                local value = setmetatable({}, { __tostring = callable })
                local task = coroutine.create(function() return tostring(value) end)
                local resumed, failure = coroutine.resume(task)
                print(resumed, type(failure))
                return resumed, failure
