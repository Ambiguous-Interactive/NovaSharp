-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/CompilerDispatchFoldingTUnitTests.cs:235
-- @test: CompilerDispatchFoldingTUnitTests.DebuggerAttachedFromAnotherThreadDuringPlainLoopSwitchesToInstrumentedLoop
local sum = 0
for i = 1, 64 do
    sum = sum + probe()
end
return sum
