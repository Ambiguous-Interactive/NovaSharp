-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/CompilerDispatchFoldingTUnitTests.cs:276
-- @test: CompilerDispatchFoldingTUnitTests.DebuggerAttachedFromIndexMetamethodCallbackSwitchesToInstrumentedLoop
local target = setmetatable({}, { __index = index_callback })
local value = target.missing
return value
