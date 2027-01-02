-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/LibraryNumberArgumentTUnitTests.cs:216
-- @test: LibraryNumberArgumentTUnitTests.SharedNumberCoercionReachesOtherLibraryFunctions
-- Compatibility notes: Test targets Lua 5.1; Lua 5.3+: bitwise OR; Lua 5.3+: math.tointeger (5.3+)
local numericTime = os.time({year=2000, month=1, day=1, hour=0, min=0, sec=0})
local stringTime = os.time({year='0x7d0', month='0x1', day='0x1', hour='0x0', min='0x0', sec='0x0'})
local negativeZeroTime = os.time({year=2000, month=1, day=1, hour=-0.0, min=0, sec=0})
local negativeZeroStringTime = os.time({year=2000, month=1, day=1, hour='-0.0', min=0, sec=0})
local toInteger = math.tointeger and math.tointeger('9223372036854775807') or 'n/a'
local function outOfRangeOutcome()
  if _VERSION == 'Lua 5.1' or _VERSION == 'Lua 5.2' then return 'legacy' end
  local ok, err = pcall(os.time, {year='4294969296', month=1, day=1})
  if ok then return 'accepted' end
  return tostring(err):find('out-of-bound', 1, true) and 'out-of-bound' or 'error'
end
local function selectOutcome(index, first, second)
  local ok, result = pcall(function() return table.concat({select(index, first, second)}) end)
  if not ok then return 'error' end
  return result == '' and 'empty' or result
end
local summary = table.concat({
  tostring(string.byte('abc', '0x2')),
  string.sub('abcdef', '0x2', '0x4'),
  string.char('0x41'),
  tostring(select('0x2', 'a', 'b', 'c')),
  tostring(math.tointeger and math.tointeger('0x10') or 'n/a'),
  tostring(toInteger),
  tostring(numericTime == stringTime),
  tostring(os.date('%Y', '0x10') == os.date('%Y', 16)),
  tostring(negativeZeroTime == numericTime),
  tostring(negativeZeroStringTime == numericTime),
  outOfRangeOutcome(),
  selectOutcome('4294967297', 'a', 'b'),
  selectOutcome('4294967296', 'a', 'b'),
  selectOutcome('-4294967295', 'a', 'b'),
}, '|')
print(summary)
return summary
