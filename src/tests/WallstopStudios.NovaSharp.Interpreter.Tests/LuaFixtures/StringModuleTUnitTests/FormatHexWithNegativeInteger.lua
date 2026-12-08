-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/StringModuleTUnitTests.cs:2140
-- @test: StringModuleTUnitTests.FormatHexWithNegativeInteger
-- Lua 5.1 formats a C long, which is 32 bits on Windows, so the result is returned, not printed.
local ok, value = pcall(string.format, '%x', -1)
value = value:gsub("'string%.format'", "'format'")
return value
