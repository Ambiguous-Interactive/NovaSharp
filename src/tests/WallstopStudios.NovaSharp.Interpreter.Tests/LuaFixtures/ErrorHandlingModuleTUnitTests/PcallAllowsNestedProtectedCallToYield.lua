-- @lua-versions: 5.2, 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1079
-- @test: ErrorHandlingModuleTUnitTests.PcallAllowsNestedProtectedCallToYield
-- Compatibility notes: Test targets Lua 5.2+
local task = coroutine.create(function()
                    return pcall(pcall, function() coroutine.yield('pause') end)
                end)
                local firstOk, first = coroutine.resume(task)
                local secondOk, second = coroutine.resume(task)
                print(firstOk, first, secondOk, second)
                return firstOk, first, secondOk, second
