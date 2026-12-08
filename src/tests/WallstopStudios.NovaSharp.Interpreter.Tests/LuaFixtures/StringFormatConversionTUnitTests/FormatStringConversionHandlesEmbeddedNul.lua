-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:103
-- @test: StringFormatConversionTUnitTests.FormatStringConversionHandlesEmbeddedNul
local function bytes(s)
  local out = {}
  for i = 1, #s do out[i] = s:byte(i) end
  return table.concat(out, ',')
end
local plain = bytes(string.format('%s', 'a\0b'))
local ok, padded = pcall(string.format, '%5s', 'a\0b')
local long = #string.format('%s', string.rep('x', 120) .. '\0y')
local summary = plain .. ' ' .. tostring(ok) .. ' ' .. (ok and bytes(padded) or (padded:gsub("'string%.format'", "'format'"))) .. ' ' .. long
print(summary)
return summary
