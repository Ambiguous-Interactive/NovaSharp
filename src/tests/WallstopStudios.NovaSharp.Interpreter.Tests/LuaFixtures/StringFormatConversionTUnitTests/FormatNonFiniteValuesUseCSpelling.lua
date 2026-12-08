-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:83
-- @test: StringFormatConversionTUnitTests.FormatNonFiniteValuesUseCSpelling
local nan = 0 / 0
local summary = string.format('[%f|%5.1e|%-6g|%+G|% E]', math.huge, -math.huge, math.huge,
  math.huge, math.huge) .. ' ' .. string.format('%f|%e|%g|%G', nan, nan, nan, nan):gsub('%-', '')
print(summary)
-- The sign of 0/0 and the spelling of NaN depend on the platform, so padded NaN and the 0 flag are returned, not printed.
local padded = { string.format('%5.1e|%-6g|%+G|% f|%05f', nan, nan, nan, nan, nan),
  string.format('%5.1e|%-6g|%+G|% f|%05f', -nan, -nan, -nan, -nan, -nan) }
table.sort(padded)
return summary .. ' ' .. table.concat(padded, ' ') .. ' ' .. string.format('%010f', -math.huge)
