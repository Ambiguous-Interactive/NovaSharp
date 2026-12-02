-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/CoroutineModuleTUnitTests.cs:2553
-- @test: CoroutineModuleTUnitTests.WrappedResumeResultsSurviveSubsequentResumes
local wrapped = coroutine.wrap(function()
                    while true do coroutine.yield(1, 2, 3) end
                end)
                return function() return wrapped() end
