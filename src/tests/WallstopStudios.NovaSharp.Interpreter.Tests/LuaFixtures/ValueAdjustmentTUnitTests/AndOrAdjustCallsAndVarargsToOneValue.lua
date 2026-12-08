-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/ValueAdjustmentTUnitTests.cs:76
-- @test: ValueAdjustmentTUnitTests.AndOrAdjustCallsAndVarargsToOneValue
local function three() return 1, 2, 3 end
local function none() end
local function count(...) return select('#', ...) end
local object = { pair = function(self) return 7, 8 end }
local function varargs(...)
  return count(... or 0) .. '/' .. count(true and ...) .. '/' .. count(nil or ...)
end
local list = { true and three() }
local out = {
  count(three() or 0),
  count(true and three()),
  count(false or three()),
  count(nil and 1 or three()),
  count(true and true and three()),
  count(false or object:pair()),
  count(true and none()),
  count(false or none()),
  count(none() or nil),
  #list,
  count((function() return true and three() end)()),
  count((function() return 0, false or three() end)()),
  varargs(5, 6, 7),
  varargs(),
  tostring((true and none())),
}
local summary = table.concat(out, ' ')
print(summary)
return summary
