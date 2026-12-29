-- @lua-versions: 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:33
-- @test: CallStackItemPoolReuseTUnitTests.FunctionPropertyRoundTripsClosureAndClearsOnReset
-- Compatibility notes: Test targets Lua 5.4+
return function() return 1 end
