-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Sandbox/SandboxInstructionLimitTUnitTests.cs:202
-- @test: SandboxInstructionLimitTUnitTests.NumericLoopChargesOneInstructionPerIteration
-- Compatibility notes: Test class 'SandboxInstructionLimitTUnitTests' uses NovaSharp-specific Sandbox functionality
for i = 1, 1100 do end
