-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/CompilerDispatchFoldingTUnitTests.cs
-- @test: CompilerDispatchFoldingTUnitTests.DebuggerAttachedFromHostCallbackSwitchesToInstrumentedLoop

attach()
local value = 1 + 2
return value
