-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/CompilerDispatchFoldingTUnitTests.cs:132
-- @test: CompilerDispatchFoldingTUnitTests.DebuggerStillVisitsTheFunctionEntryMeta
local function add(a, b) return a + b end
return add(2, 3)
