-- @lua-versions: 5.3+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/LibraryNumberArgumentTUnitTests.cs:182
-- @test: LibraryNumberArgumentTUnitTests.RepPreservesLongHexIntegerWrapForCount
-- Compatibility notes: Test targets Lua 5.1
local repeated = string.rep('a', '0x10000000000000002')
print(repeated)
return repeated
