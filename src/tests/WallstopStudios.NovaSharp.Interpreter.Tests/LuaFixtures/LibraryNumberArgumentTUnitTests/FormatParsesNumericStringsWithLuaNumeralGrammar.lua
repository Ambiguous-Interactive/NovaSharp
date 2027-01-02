-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/LibraryNumberArgumentTUnitTests.cs:27
-- @test: LibraryNumberArgumentTUnitTests.FormatParsesNumericStringsWithLuaNumeralGrammar
-- Compatibility notes: Test targets Lua 5.1; Lua 5.3+: bitwise OR; Lua 5.2+: hex float with exponent (5.2+)
local function classify(message)
  if message:find('number expected', 1, true) then return 'not-number' end
  if message:find('number has no integer representation', 1, true) then return 'no-int' end
  if message:find('not a number in proper range', 1, true)
    or message:find('not a non-negative number in proper range', 1, true) then return 'range' end
  return 'error'
end
local function describe(value)
  local ok, formatted = pcall(string.format, '%d', value)
  local outOfRange = value == '9223372036854775807' or value == '0xffffffffffffffff'
  if not ok then
    local outcome = classify(tostring(formatted))
    if _VERSION == 'Lua 5.2' and outOfRange and outcome == 'range' then
      return 'out-of-range'
    end
    return outcome
  end
  if value == 'nan' then return 'accepted' end
  -- Casts of out-of-range doubles are CPU-defined before Lua 5.3.
  if _VERSION == 'Lua 5.1' and outOfRange then return 'accepted' end
  if _VERSION == 'Lua 5.2' and outOfRange then return 'out-of-range' end
  return formatted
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
  describe('\t0x10\n'),
  describe('\194\16016'),
}, '|')
print(summary)
return summary
