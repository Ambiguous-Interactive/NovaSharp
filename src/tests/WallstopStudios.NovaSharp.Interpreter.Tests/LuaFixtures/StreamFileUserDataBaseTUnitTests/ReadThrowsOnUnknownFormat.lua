-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: true
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/StreamFileUserDataBaseTUnitTests.cs:1033
-- @test: StreamFileUserDataBaseTUnitTests.ReadThrowsOnUnknownFormat
-- Compatibility notes: Uses injected variable: file
file:read('*z')
