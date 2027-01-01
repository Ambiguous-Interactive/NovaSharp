-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:877
-- @test: WeakTableTUnitTests.AnotherScriptCollectionAppliesDeferredWeakMigration
collectgarbage('collect')
