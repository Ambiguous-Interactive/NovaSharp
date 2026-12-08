-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/ValueAdjustmentTUnitTests.cs:25
-- @test: ValueAdjustmentTUnitTests.MissingArgumentsBindNil
local function none() end
local function show(...)
  local parts = { select('#', ...) }
  for i = 1, select('#', ...) do
    parts[#parts + 1] = tostring((select(i, ...)))
  end
  return table.concat(parts, ',')
end
local function two(a, b) return show(a, b) end
local function rest(a, ...) return show(a, ...) end
local callable = setmetatable({}, { __call = function(_, a, b) return show(a, b) end })
local inserted = {}
table.insert(inserted, 'x', none())
local out = {
  two(1, none()),
  (function() return two(1, none()) end)(),
  (function() local r = two(1, none()) return r end)(),
  two(none(), none()),
  two(1, (none())),
  rest(none(), none()),
  rest(1, none(), 3),
  rest(none()),
  callable(1, none()),
  coroutine.wrap(function(a, b) return show(a, b) end)(1, none()),
  show(type((none()))),
  show(select('#', 1, (none()))),
  show(inserted[1], #inserted),
}
local summary = table.concat(out, ' ')
print(summary)
return summary
