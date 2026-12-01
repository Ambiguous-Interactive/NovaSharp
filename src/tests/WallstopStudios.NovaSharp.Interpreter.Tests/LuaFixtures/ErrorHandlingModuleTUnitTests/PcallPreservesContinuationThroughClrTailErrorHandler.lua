-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:769
-- @test: ErrorHandlingModuleTUnitTests.PcallPreservesContinuationThroughClrTailErrorHandler
return pcall(tailing)
