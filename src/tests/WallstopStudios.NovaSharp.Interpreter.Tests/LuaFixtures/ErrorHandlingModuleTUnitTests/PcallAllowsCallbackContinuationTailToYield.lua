-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:855
-- @test: ErrorHandlingModuleTUnitTests.PcallAllowsCallbackContinuationTailToYield
yieldingTail = function() coroutine.yield('pause') end
                local task = coroutine.create(function() return pcall(tailing) end)
                local firstOk, first = coroutine.resume(task)
                local secondOk, second, extra = coroutine.resume(task)
                return firstOk, first, secondOk, second, extra
