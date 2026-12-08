-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:22
-- @test: StringFormatConversionTUnitTests.FormatCharacterConversionWrapsToAByte
local function bytes(s)
  local out = {}
  for i = 1, #s do out[i] = s:byte(i) end
  return table.concat(out, ',')
end
local summary = bytes(string.format('%c%c%c|%3c|%-3c|', -1, 321, 0, 0, 0))
print(summary)
return summary
