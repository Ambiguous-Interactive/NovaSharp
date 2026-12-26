-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/CoroutineModuleTUnitTests.cs:2761
-- @test: CoroutineModuleTUnitTests.ResumeResultsSurviveSubsequentResumesInLua
local co = coroutine.create(function(a, b, c)
                    while true do
                        a, b, c = coroutine.yield(a, b, c)
                    end
                end)
                local ok1, a1, b1, c1 = coroutine.resume(co, 1, 2, 3)
                local ok2, a2, b2, c2 = coroutine.resume(co, 4, 5, 6)
                local ok3, a3, b3, c3 = coroutine.resume(co, 7, 8, 9)
                return ok1, a1, b1, c1, ok2, a2, b2, c2, ok3, a3, b3, c3
