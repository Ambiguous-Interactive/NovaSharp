-- @lua-versions: 5.2, 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1103
-- @test: ErrorHandlingModuleTUnitTests.PcallTostringRejectsMetamethodYield
-- Compatibility notes: Test targets Lua 5.2+
local value = setmetatable({}, { __tostring = function()
                    coroutine.yield('pause')
                    return 'ok'
                end })
                local task = coroutine.create(function() return pcall(tostring, value) end)
                local resumed, ok, failure = coroutine.resume(task)
                print(resumed, ok, type(failure))
                return resumed, ok, failure
