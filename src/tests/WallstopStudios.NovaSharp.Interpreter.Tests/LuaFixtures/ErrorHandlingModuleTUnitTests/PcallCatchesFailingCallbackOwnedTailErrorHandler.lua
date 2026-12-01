-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:957
-- @test: ErrorHandlingModuleTUnitTests.PcallCatchesFailingCallbackOwnedTailErrorHandler
local ok, problem = pcall(tailing)
                local handlerOk, handlerProblem = xpcall(tailing, function(e)
                    return 'outer-handled'
                end)
                return ok, problem, handlerOk, handlerProblem
