-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/StreamFileUserDataBaseTUnitTests.cs:265
-- @test: StreamFileUserDataBaseTUnitTests.CloseFlushFailureStillClosesAndUntracksHandle
-- Compatibility notes: Uses injected variable: file
file:write('buffered')
