-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1206
-- @test: ErrorHandlingModuleTUnitTests.PcallCompletesNestedPcallTailCall
local ok, innerOk, problem = pcall(pcall, function() error('boom', 0) end)
                print(ok, innerOk, problem)
                return ok, innerOk, problem
