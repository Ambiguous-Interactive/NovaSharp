-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1042
-- @test: ErrorHandlingModuleTUnitTests.XpcallComposesCallbackPreUnwindHandler
local ok, problem = xpcall(tailing, function(e) return 'outer:' .. e end)
                return ok, problem
