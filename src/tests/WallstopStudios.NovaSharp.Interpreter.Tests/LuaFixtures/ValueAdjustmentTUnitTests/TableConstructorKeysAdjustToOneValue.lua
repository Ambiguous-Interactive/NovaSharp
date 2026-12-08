-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/ValueAdjustmentTUnitTests.cs:122
-- @test: ValueAdjustmentTUnitTests.TableConstructorKeysAdjustToOneValue
local function three() return 1, 2, 3 end
local function none() end
local function keyed(...) return { [...] = 'v' } end
local t = { [three()] = 'a', [three() + 1] = 'b' }
local key = next(keyed(4, 5))
local out = {
  tostring(t[1]),
  tostring(t[2]),
  tostring(key),
  tostring(rawget(keyed(6, 7), 6)),
  tostring(({ x = none() }).x),
  tostring(({ [1] = three() })[1]),
  (select(2, pcall(function() return { [none()] = 1 } end)):match('table index is nil') or 'no error'),
}
local summary = table.concat(out, ' ')
print(summary)
return summary
