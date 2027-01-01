-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:724
-- @test: WeakTableTUnitTests.SharedHostMetatableDefersForeignMigrationWhileScriptActive
collectgarbage('collect')
