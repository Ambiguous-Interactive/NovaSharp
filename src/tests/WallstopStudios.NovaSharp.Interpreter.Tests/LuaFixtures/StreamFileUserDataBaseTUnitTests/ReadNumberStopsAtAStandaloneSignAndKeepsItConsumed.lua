-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/StreamFileUserDataBaseTUnitTests.cs:998
-- @test: StreamFileUserDataBaseTUnitTests.ReadNumberStopsAtAStandaloneSignAndKeepsItConsumed
-- Compatibility notes: Uses injected variable: file
return select('#', file:read('*n', '*l')), file:read('*l'), file:read('*l')
