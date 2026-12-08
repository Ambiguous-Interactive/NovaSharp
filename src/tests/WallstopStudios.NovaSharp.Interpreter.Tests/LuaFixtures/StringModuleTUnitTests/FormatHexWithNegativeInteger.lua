-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/StringModuleTUnitTests.cs:2140
-- @test: StringModuleTUnitTests.FormatHexWithNegativeInteger
local ok, value = pcall(string.format, '%x', -1)
value = value:gsub("'string%.format'", "'format'")
print(value)
return value
