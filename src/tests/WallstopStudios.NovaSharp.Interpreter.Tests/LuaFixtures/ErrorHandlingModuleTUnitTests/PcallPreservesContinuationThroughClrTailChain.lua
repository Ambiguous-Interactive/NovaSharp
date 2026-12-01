-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:723
-- @test: ErrorHandlingModuleTUnitTests.PcallPreservesContinuationThroughClrTailChain
return pcall(tailing)
