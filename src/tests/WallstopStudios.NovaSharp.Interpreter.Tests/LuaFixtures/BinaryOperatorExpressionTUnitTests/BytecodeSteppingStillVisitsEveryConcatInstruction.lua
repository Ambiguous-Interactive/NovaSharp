-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Tree/Expressions/BinaryOperatorExpressionTUnitTests.cs:BytecodeSteppingStillVisitsEveryConcatInstruction
-- @test: BinaryOperatorExpressionTUnitTests.BytecodeSteppingStillVisitsEveryConcatInstruction

local value = 'a' .. 'b' .. 'c' .. 'd'; return value
