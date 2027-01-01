-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:1075
-- @test: WeakTableTUnitTests.CollectGarbageInAnotherScriptSweepsWeakValueTombstones
collectgarbage('collect'); collectgarbage('collect');
