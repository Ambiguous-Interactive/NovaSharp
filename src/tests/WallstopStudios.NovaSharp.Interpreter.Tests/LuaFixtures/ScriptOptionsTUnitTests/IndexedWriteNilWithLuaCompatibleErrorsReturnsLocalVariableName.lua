-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: true
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ScriptExecution/ScriptOptionsTUnitTests.cs:269
-- @test: ScriptOptionsTUnitTests.IndexedWriteNilWithLuaCompatibleErrorsReturnsLocalVariableName
local values = nil; local index = 1; values[index] = 1
