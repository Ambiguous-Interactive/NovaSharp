-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:885
-- @test: WeakTableTUnitTests.AnotherScriptCollectionAppliesDeferredWeakMigration
collectgarbage('collect')
