-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:401
-- @test: WeakTableTUnitTests.CollectGarbageRefreshesWeakModesAcrossScripts
collectgarbage('collect'); collectgarbage('collect')
