-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/ValueAdjustmentTUnitTests.cs:80
-- @test: ValueAdjustmentTUnitTests.VarargsReceiveNoValueFromACallThatReturnedNothing
local function n(...) return select('#', ...) end
local function second(...) return tostring((select(2, ...))) end
local out = {
  n(pcall(table.insert, {}, 1)),
  n(pcall(table.sort, {})),
  n(pcall(select, 2, 1)),
  n(pcall(select, 1, 'a', 'b')),
  n(pcall(function() return 1, nil end)),
  n(pcall(coroutine.wrap(function() end))),
  n(xpcall(function() end, print)),
  n(coroutine.resume(coroutine.create(function() end))),
  n(coroutine.resume(coroutine.create(function() return 1, nil end))),
  n(1, pcall(table.insert, {}, 1)),
  second(pcall(select, 1, 'a', 'b')),
  second(pcall(table.insert, {}, 1)),
}
local summary = table.concat(out, ' ')
print(summary)
return summary
