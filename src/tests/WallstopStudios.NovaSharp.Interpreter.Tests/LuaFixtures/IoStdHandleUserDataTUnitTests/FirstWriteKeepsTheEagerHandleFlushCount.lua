-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoStdHandleUserDataTUnitTests.cs:260
-- @test: IoStdHandleUserDataTUnitTests.FirstWriteKeepsTheEagerHandleFlushCount
io.write('x')
