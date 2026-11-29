-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoStdHandleUserDataTUnitTests.cs:54
-- @test: IoStdHandleUserDataTUnitTests.StdHandlesRemainDistinct
return io.stdin ~= io.stdout, io.stdout ~= io.stderr, io.stdin ~= io.stderr
