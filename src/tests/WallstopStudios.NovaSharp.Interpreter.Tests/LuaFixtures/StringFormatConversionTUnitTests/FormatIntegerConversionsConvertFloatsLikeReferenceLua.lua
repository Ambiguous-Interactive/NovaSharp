-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:138
-- @test: StringFormatConversionTUnitTests.FormatIntegerConversionsConvertFloatsLikeReferenceLua
local out = {}
for _, case in ipairs({ { '%d', 2 ^ 63 }, { '%d', -2 ^ 63 }, { '%x', 2 ^ 63 }, { '%x', 2 ^ 64 },
  { '%x', -3.7 }, { '%u', 3.7 }, { '%o', 0 / 0 } }) do
  local ok, value = pcall(string.format, case[1], case[2])
  out[#out + 1] = ok and value or (value:gsub("'string%.format'", "'format'"):gsub("'%?'", "'format'"))
end
local summary = table.concat(out, ' | ')
print(summary)
return summary
