-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1007
-- @test: ErrorHandlingModuleTUnitTests.XpcallKeepsExplicitNilHandlerAfterPreUnwindHandler
return xpcall(tailing, nil)
