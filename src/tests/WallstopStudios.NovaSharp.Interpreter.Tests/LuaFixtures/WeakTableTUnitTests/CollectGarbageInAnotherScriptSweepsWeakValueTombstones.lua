-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:1031
-- @test: WeakTableTUnitTests.CollectGarbageInAnotherScriptSweepsWeakValueTombstones
collectgarbage('collect'); collectgarbage('collect');
