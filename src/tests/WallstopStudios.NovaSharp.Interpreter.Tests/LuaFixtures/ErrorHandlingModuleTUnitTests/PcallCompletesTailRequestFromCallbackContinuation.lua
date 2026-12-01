-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:675
-- @test: ErrorHandlingModuleTUnitTests.PcallCompletesTailRequestFromCallbackContinuation
return pcall(tailing)
