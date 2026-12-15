-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/TableTUnitTests.cs:248
-- @test: TableTUnitTests.ExistingIntegerEntryUpdateRejectsForeignScriptResource
local values = { 1 }
values[1] = foreign()
return values[1]
