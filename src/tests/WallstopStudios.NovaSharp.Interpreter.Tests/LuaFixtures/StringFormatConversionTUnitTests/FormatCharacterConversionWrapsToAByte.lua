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
local function convert(codes)
  local out = {}
  for _, code in ipairs(codes) do
    local ok, value = pcall(string.format, '%c', code)
    out[#out + 1] = ok and bytes(value) or (value:gsub("'string%.format'", "'format'"):gsub("'%?'", "'format'"))
  end
  return table.concat(out, ';')
end
local summary = bytes(string.format('%c%c%c|%3c|%-3c|', -1, 321, 0, 0, 0)) .. ' ' .. convert({ 255, 256, 65.5 })
print(summary)
-- Codes outside the C int range convert by the CPU's rules before Lua 5.3, so they are returned, not printed.
return summary .. ' ' .. convert({ 2 ^ 31 + 65, 2 ^ 32 + 65, -2 ^ 31 - 1, math.huge })
