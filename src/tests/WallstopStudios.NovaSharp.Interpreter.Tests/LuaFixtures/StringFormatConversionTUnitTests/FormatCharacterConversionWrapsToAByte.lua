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
-- Codes outside the C int range convert by the CPU's rules before Lua 5.3, so they are returned, not printed.
local wide = {}
for _, code in ipairs({ 2 ^ 31 + 65, 2 ^ 32 + 65, -2 ^ 31 - 1 }) do
  wide[#wide + 1] = bytes(string.format('%c', code))
end
return summary .. ' ' .. table.concat(wide, ';')
