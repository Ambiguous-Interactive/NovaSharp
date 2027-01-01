-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:469
-- @test: WeakTableTUnitTests.CollectGarbageRefreshesWeakModesAcrossScripts
collectgarbage('collect'); collectgarbage('collect')
