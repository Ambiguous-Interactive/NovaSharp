-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/CoroutineModuleTUnitTests.cs:2618
-- @test: CoroutineModuleTUnitTests.WrappedResumeResultsSurviveSubsequentResumes
local wrapped = coroutine.wrap(function(a, b, c)
                    while true do a, b, c = coroutine.yield(a, b, c) end
                end)
                local function take(n) return wrapped(n, n + 1, n + 2) end
                local a1, b1, c1 = take(1)
                local a2, b2, c2 = take(4)
                assert(a1 == 1 and b1 == 2 and c1 == 3)
                assert(a2 == 4 and b2 == 5 and c2 == 6)
                return take
