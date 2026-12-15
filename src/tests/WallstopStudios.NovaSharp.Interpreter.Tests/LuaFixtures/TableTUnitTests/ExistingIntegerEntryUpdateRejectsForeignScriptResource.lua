-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: true
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/TableTUnitTests.cs:248
-- @test: TableTUnitTests.ExistingIntegerEntryUpdateRejectsForeignScriptResource
local values = { 1 }
local key = #"a"
values[key] = foreign()
return values[key]
