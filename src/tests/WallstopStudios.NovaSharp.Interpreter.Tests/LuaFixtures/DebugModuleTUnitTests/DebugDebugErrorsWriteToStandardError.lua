-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/DebugModuleTUnitTests.cs:1360
-- @test: DebugModuleTUnitTests.DebugDebugErrorsWriteToStandardError
-- Compatibility notes: NovaSharp: debug.debug() is interactive/platform-dependent; Test targets Lua 5.1
debug.debug()
