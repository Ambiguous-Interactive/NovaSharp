-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ComparisonResultTUnitTests.cs:45
-- @test: ComparisonResultTUnitTests.BytecodeSteppingStillVisitsComparisonCoercions
local a, b, s, t = 1, 2, 'a', 'b'
                local lt = a < b
                local le = a <= b
                local eq = s == t
                local ge = b >= a
                return lt, le, eq, ge
