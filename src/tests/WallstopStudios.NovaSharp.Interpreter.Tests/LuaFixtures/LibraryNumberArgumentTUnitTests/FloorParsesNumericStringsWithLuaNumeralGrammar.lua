-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/LibraryNumberArgumentTUnitTests.cs:78
-- @test: LibraryNumberArgumentTUnitTests.FloorParsesNumericStringsWithLuaNumeralGrammar
-- Compatibility notes: Test targets Lua 5.1; Lua 5.3+: bitwise OR; Lua 5.3+: math.type (5.3+); Lua 5.2+: hex float with exponent (5.2+)
local function describe(value)
  local ok, result = pcall(math.floor, value)
  if not ok then return 'error' end
  if value == 'nan' then
    if result ~= result then return 'nan' end
    return 'number'
  end
  local kind = math.type and math.type(result) or 'number'
  local text
  if result == 2 ^ 63 then
    text = '2^63'
  elseif result == 2 ^ 64 then
    text = '2^64'
  else
    text = tostring(result)
  end
  return kind .. ':' .. text
end
local summary = table.concat({
  describe('0x10'),
  describe(' 0x1p4 '),
  describe(' 1e2 '),
  describe('9223372036854775807'),
  describe('0xffffffffffffffff'),
  describe('nan'),
  describe('1.5'),
  describe('nope'),
}, '|')
print(summary)
return summary
