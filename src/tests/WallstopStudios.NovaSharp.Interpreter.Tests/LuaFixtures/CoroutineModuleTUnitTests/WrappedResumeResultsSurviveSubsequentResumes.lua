-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/CoroutineModuleTUnitTests.cs:2618
-- @test: CoroutineModuleTUnitTests.WrappedResumeResultsSurviveSubsequentResumes
local wrapped = coroutine.wrap(function(a, b, c)
                    while true do a, b, c = coroutine.yield(a, b, c) end
                end)
                return function(n) return wrapped(n, n + 1, n + 2) end
