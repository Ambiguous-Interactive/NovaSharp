-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:1039
-- @test: WeakTableTUnitTests.CollectGarbageInAnotherScriptSweepsWeakValueTombstones
collectgarbage('collect'); collectgarbage('collect');
