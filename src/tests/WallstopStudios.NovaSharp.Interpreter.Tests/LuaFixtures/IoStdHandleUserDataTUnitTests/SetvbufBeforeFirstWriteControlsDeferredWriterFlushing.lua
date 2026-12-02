-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoStdHandleUserDataTUnitTests.cs:166
-- @test: IoStdHandleUserDataTUnitTests.SetvbufBeforeFirstWriteControlsDeferredWriterFlushing
io.stdout:setvbuf('full') io.write('buffered') return io.flush
