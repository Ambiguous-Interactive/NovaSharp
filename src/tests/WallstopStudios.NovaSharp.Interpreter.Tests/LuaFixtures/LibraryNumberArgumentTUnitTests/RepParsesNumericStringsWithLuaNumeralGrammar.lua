-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/LibraryNumberArgumentTUnitTests.cs:137
-- @test: LibraryNumberArgumentTUnitTests.RepParsesNumericStringsWithLuaNumeralGrammar
-- Compatibility notes: Test targets Lua 5.1; Lua 5.3+: bitwise OR
local function describe(value)
  local ok, result = pcall(string.rep, 'a', value)
  if not ok then
    local message = tostring(result)
    if message:find('number expected', 1, true) then return 'not-number' end
    if message:find('number has no integer representation', 1, true) then return 'no-int' end
    return 'error'
  end
  return result
end
local summary = table.concat({
  describe('0x2'),
  describe(' 0x2 '),
  describe('1e1'),
  describe('2.5'),
  describe('nope'),
}, '|')
print(summary)
return summary
