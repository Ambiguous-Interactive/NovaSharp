-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoModuleTUnitTests.cs:520
-- @test: IoModuleTUnitTests.OpenFilePassesNulTruncatedNameToPlatformAccessor
-- Compatibility notes: NovaSharp: unresolved C# interpolation placeholder; Test targets all Lua versions
local f = assert(io.open('{escapedPath}\0suffix', 'w'))
                f:write('nul payload')
                f:close()
